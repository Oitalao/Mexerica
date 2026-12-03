using System;
using System.IO;

namespace Mexerica;

/// Som de "terminou": duas notas suaves e curtas, bem baixas, só para trabalhos demorados. Desliga em Configurações → Arquivos novos.
static class Chime
{
    /// Trabalho mais curto que isto termina em silêncio: a pessoa ainda está olhando.
    public const int AfterSeconds = 10;

    static byte[]? wave;
    static System.Media.SoundPlayer? player;

    public static void Play(bool evenIfOff = false)
    {
        if (!evenIfOff && !Config.Now.DoneSound) return;
        try
        {
            wave ??= Make();
            player?.Dispose();
            player = new System.Media.SoundPlayer(new MemoryStream(wave));
            player.Play(); // não espera o som acabar
        }
        catch (Exception ex) { Log.Write("som: " + ex.Message); }
    }

    /// WAV mono de 16 bits: Mi5 e Lá5 em seno puro, com entrada macia e sumindo aos poucos, a 9% do volume máximo.
    static byte[] Make()
    {
        const int rate = 44100;
        const double volume = 0.09;
        (double hz, double start, double length)[] notes = { (659.25, 0, 0.26), (880.0, 0.11, 0.34) };
        int total = (int)(rate * 0.48);
        var samples = new double[total];
        foreach (var (hz, start, length) in notes)
        {
            int from = (int)(start * rate), count = (int)(length * rate);
            for (int i = 0; i < count && from + i < total; i++)
            {
                double t = i / (double)rate;
                double attack = Math.Min(1, t / 0.012);
                double decay = Math.Exp(-t * 11);
                double tail = Math.Min(1, (count - i) / (0.02 * rate));
                samples[from + i] += Math.Sin(2 * Math.PI * hz * t) * attack * decay * tail;
            }
        }
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        int bytes = total * 2;
        w.Write("RIFF"u8); w.Write(36 + bytes); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(bytes);
        foreach (var s in samples) w.Write((short)(Math.Clamp(s * volume, -1, 1) * short.MaxValue));
        w.Flush();
        return ms.ToArray();
    }
}
