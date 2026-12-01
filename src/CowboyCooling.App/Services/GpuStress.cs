using System.Diagnostics;
using Vortice.D3DCompiler;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace CowboyCooling.App.Services;

/// <summary>
/// Puts the graphics card under full load with a Direct3D 11 compute shader (math only, no drawing).
/// It never changes clocks, voltage, power limits or fans. Each batch is kept short (about 50 ms), so
/// Windows never thinks the card hangs. Stop() ends the load within one batch.
/// </summary>
public sealed class GpuStress : IDisposable
{
    private const string Shader = @"
RWStructuredBuffer<float> Output : register(u0);
[numthreads(256, 1, 1)]
void main(uint3 id : SV_DispatchThreadID)
{
    float a = id.x * 0.0001f;
    float b = 1.0001f;
    [loop] for (int i = 0; i < 2048; i++)
    {
        a = mad(a, b, sin(a) * 0.5f);
        b = mad(b, 0.9999f, 0.0001f);
    }
    Output[id.x] = a;
}";

    private const int MaxGroups = 65535;
    private CancellationTokenSource? _cts;
    private Task? _task;

    public bool Running => _task is { IsCompleted: false };

    /// <summary>Set when the load stopped because of an error.</summary>
    public string? Failed { get; private set; }

    /// <summary>The name of the graphics card that the test uses (the one with the most video memory).</summary>
    public string? CardName { get; private set; }

    /// <summary>Starts the load on a background thread. Returns an error text, or null when it runs.</summary>
    public string? Start()
    {
        if (Running) return null;
        _cts = new CancellationTokenSource();
        var ready = new TaskCompletionSource<string?>();
        var token = _cts.Token;
        _task = Task.Factory.StartNew(() => Run(token, ready), TaskCreationOptions.LongRunning);
        return ready.Task.Wait(TimeSpan.FromSeconds(15)) ? ready.Task.Result : "The Graphics Card did not answer.";
    }

    public void Stop()
    {
        _cts?.Cancel();
        try { _task?.Wait(TimeSpan.FromSeconds(3)); } catch (AggregateException) { }
    }

    private void Run(CancellationToken token, TaskCompletionSource<string?> ready)
    {
        ID3D11Device? device = null;
        ID3D11DeviceContext? context = null;
        try
        {
            using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
            IDXGIAdapter1? best = null;
            for (uint i = 0; factory.EnumAdapters1(i, out var adapter).Success; i++)
            {
                var d = adapter.Description1;
                if ((d.Flags & AdapterFlags.Software) != 0 || (best is not null && best.Description1.DedicatedVideoMemory >= d.DedicatedVideoMemory)) { adapter.Dispose(); continue; }
                best?.Dispose();
                best = adapter;
            }
            if (best is null) { ready.TrySetResult("No Graphics Card found."); return; }
            CardName = best.Description1.Description;
            D3D11.D3D11CreateDevice(best, DriverType.Unknown, DeviceCreationFlags.None, new[] { FeatureLevel.Level_11_0 }, out device, out context).CheckError();
            best.Dispose();

            var code = Compiler.Compile(Shader, "main", "stress.hlsl", "cs_5_0");
            using var cs = device!.CreateComputeShader(code.Span);
            const int maxThreads = MaxGroups * 256;
            using var buffer = device.CreateBuffer(new BufferDescription(maxThreads * 4, BindFlags.UnorderedAccess, ResourceUsage.Default, CpuAccessFlags.None, ResourceOptionFlags.BufferStructured, 4));
            using var uav = device.CreateUnorderedAccessView(buffer);
            using var query = device.CreateQuery(new QueryDescription(QueryType.Event));
            context!.CSSetShader(cs);
            context.CSSetUnorderedAccessView(0, uav);
            ready.TrySetResult(null);

            // Grow the batch until one batch takes about 50 ms.
            var groups = 64;
            var sw = new Stopwatch();
            while (!token.IsCancellationRequested)
            {
                sw.Restart();
                context.Dispatch((uint)groups, 1, 1);
                context.End(query);
                context.Flush();
                while (!token.IsCancellationRequested)
                {
                    var r = context.GetData(query, IntPtr.Zero, 0, AsyncGetDataFlags.None);
                    if (r.Failure) throw new InvalidOperationException("The Graphics Card stopped answering (" + r.Code + ").");
                    if (r.Code == 0) break;
                    Thread.SpinWait(200);
                }
                var ms = sw.Elapsed.TotalMilliseconds;
                if (ms < 35 && groups < MaxGroups) groups = Math.Min(MaxGroups, groups * 2);
                else if (ms > 80 && groups > 16) groups /= 2;
            }
        }
        catch (Exception ex)
        {
            Failed = ex.Message;
            ready.TrySetResult("The test could not start on this Graphics Card: " + ex.Message);
        }
        finally
        {
            context?.ClearState();
            context?.Flush();
            context?.Dispose();
            device?.Dispose();
        }
    }

    public void Dispose() => Stop();
}
