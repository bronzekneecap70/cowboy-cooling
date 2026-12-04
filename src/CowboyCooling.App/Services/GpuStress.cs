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

    /// <summary>True when the load ended by itself at its hard time limit (a safety net if the window stops watching).</summary>
    public bool ReachedLimit { get; private set; }

    /// <summary>
    /// Starts the load on a background thread, on the card whose name matches cardName (when given).
    /// Returns an error text, or null when it runs. The load ends by itself after maxSeconds, whatever happens in the window.
    /// </summary>
    public async Task<string?> StartAsync(string? cardName, bool mustMatch, double maxSeconds)
    {
        if (Running) return null;
        _cts = new CancellationTokenSource();
        var ready = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var token = _cts.Token;
        _task = Task.Factory.StartNew(() => Run(token, ready, cardName, mustMatch, maxSeconds), TaskCreationOptions.LongRunning);
        try { return await ready.Task.WaitAsync(TimeSpan.FromSeconds(15)); }
        catch (TimeoutException) { _cts.Cancel(); return "The Graphics Card did not answer."; }
    }

    /// <summary>Ends the load. It stops within one batch (about 50-80 ms). Does not wait.</summary>
    public void Stop() => _cts?.Cancel();

    /// <summary>True when the two card names are the same card (names from the sensor library and from Windows can differ a little).</summary>
    public static bool SameCard(string a, string b)
    {
        static string N(string s) => new(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        var x = N(a); var y = N(b);
        return x.Length > 0 && y.Length > 0 && (x.Contains(y) || y.Contains(x));
    }

    private static bool ExactCard(string a, string b)
    {
        static string N(string s) => new(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        return N(a) == N(b);
    }

    private void Run(CancellationToken token, TaskCompletionSource<string?> ready, string? cardName, bool mustMatch, double maxSeconds)
    {
        ID3D11Device? device = null;
        ID3D11DeviceContext? context = null;
        try
        {
            using var factory = DXGI.CreateDXGIFactory1<IDXGIFactory1>();
            // The card that the window watches (same name). Without a name match: the card with the most video memory.
            IDXGIAdapter1? best = null;
            var bestMatches = 0;
            for (uint i = 0; factory.EnumAdapters1(i, out var adapter).Success; i++)
            {
                var d = adapter.Description1;
                // 2 = exact name, 1 = close name ("RTX 4070" in "RTX 4070 Ti"), 0 = no match.
                var matches = cardName is null ? 0 : ExactCard(d.Description, cardName) ? 2 : SameCard(d.Description, cardName) ? 1 : 0;
                var better = best is null || matches > bestMatches
                    || matches == bestMatches && d.DedicatedVideoMemory > best.Description1.DedicatedVideoMemory;
                if ((d.Flags & AdapterFlags.Software) != 0 || !better) { adapter.Dispose(); continue; }
                best?.Dispose();
                best = adapter;
                bestMatches = matches;
            }
            if (best is null) { ready.TrySetResult("No Graphics Card found."); return; }
            if (mustMatch && bestMatches == 0)
            {
                best.Dispose();
                ready.TrySetResult("This PC has more than one Graphics Card, and I could not find which one has the temperature that I read. I never run a test that I cannot watch.");
                return;
            }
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
            var total = Stopwatch.StartNew();
            while (!token.IsCancellationRequested)
            {
                if (total.Elapsed.TotalSeconds > maxSeconds) { ReachedLimit = true; break; } // hard limit, own clock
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

    /// <summary>Ends the load and waits a short time for it (window close).</summary>
    public void Dispose()
    {
        _cts?.Cancel();
        try { _task?.Wait(TimeSpan.FromSeconds(3)); } catch (AggregateException) { }
    }
}
