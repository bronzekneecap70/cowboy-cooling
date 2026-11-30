using System.IO;
using System.Media;

namespace CowboyCooling.App.Services;

/// <summary>
/// Short 8-bit sounds, made in code (square waves), so no sound files ship with the program.
/// Off by default (owner rule). Only plays when the user turned sounds on.
/// </summary>
public static class Sounds
{
    public enum Kind { Danger, Hot, AllClear }

    private static readonly Dictionary<Kind, byte[]> Cache = new();

    public static void Play(Kind kind)
    {
        try
        {
            if (!Cache.TryGetValue(kind, out var wav)) Cache[kind] = wav = Make(kind);
            using var player = new SoundPlayer(new MemoryStream(wav));
            player.Play();
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or TimeoutException) { }
    }

    // Notes as (frequency Hz, milliseconds). 0 Hz is a short rest.
    private static (double Hz, int Ms)[] Notes(Kind kind) => kind switch
    {
        Kind.Danger => new[] { (880.0, 110), (0, 40), (880, 110), (0, 40), (660, 220) },
        Kind.Hot => new[] { (660.0, 100), (0, 30), (520, 160) },
        _ => new[] { (523.0, 90), (659, 90), (784, 160) },
    };

    private static byte[] Make(Kind kind)
    {
        const int rate = 22050;
        var samples = new List<short>();
        foreach (var (hz, ms) in Notes(kind))
        {
            var n = rate * ms / 1000;
            for (var i = 0; i < n; i++)
            {
                if (hz <= 0) { samples.Add(0); continue; }
                var fade = Math.Min(1.0, (n - i) / (rate * 0.01)); // 10 ms fade-out stops clicks
                var square = (i * hz / rate) % 1.0 < 0.5 ? 1 : -1;
                samples.Add((short)(square * 6000 * fade));
            }
        }
        using var ms2 = new MemoryStream();
        using var w = new BinaryWriter(ms2);
        w.Write("RIFF"u8.ToArray()); w.Write(36 + samples.Count * 2); w.Write("WAVE"u8.ToArray());
        w.Write("fmt "u8.ToArray()); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8.ToArray()); w.Write(samples.Count * 2);
        foreach (var s in samples) w.Write(s);
        w.Flush();
        return ms2.ToArray();
    }
}
