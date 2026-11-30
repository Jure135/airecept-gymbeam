using System.Text;

namespace AiRecept.Audio;

/// <summary>Loudness measurement (ITU-R BS.1770 / EBU R128), normalisation with a look-ahead limiter, WAV output.</summary>
public static class Mastering
{
    private const int Rate = Bus.Rate;

    /// <summary>Integrated loudness in LUFS (K-weighting, 400 ms blocks, absolute and relative gate).</summary>
    public static double Loudness(Bus bus)
    {
        var l = KWeightedSquares(bus.L);
        var r = KWeightedSquares(bus.R);
        int block = Rate * 4 / 10, hop = Rate / 10;
        var powers = new List<double>();
        for (int s = 0; s + block <= bus.Length; s += hop)
        {
            double sum = 0;
            for (int i = s; i < s + block; i++) sum += l[i] + r[i];
            powers.Add(sum / block);
        }
        static double Lufs(double power) => power <= 0 ? double.NegativeInfinity : -0.691 + 10 * Math.Log10(power);
        var audible = powers.Where(p => Lufs(p) > -70).ToList();
        if (audible.Count == 0) return double.NegativeInfinity;
        var gate = Lufs(audible.Average()) - 10;
        return Lufs(audible.Where(p => Lufs(p) > gate).Average());
    }

    private static double[] KWeightedSquares(double[] x)
    {
        // BS.1770 coefficients for 48 kHz: high shelf, then RLB high-pass
        var shelf = Biquad.Raw(1.53512485958697, -2.69169618940638, 1.19839281085285, -1.69065929318241, 0.73248077421585);
        var rlb = Biquad.Raw(1, -2, 1, -1.99004745483398, 0.99007225036621);
        var y = new double[x.Length];
        for (int i = 0; i < x.Length; i++)
        {
            var v = rlb.Process(shelf.Process(x[i]));
            y[i] = v * v;
        }
        return y;
    }

    /// <summary>High-passes, brings the mix to the target loudness and keeps peaks under the ceiling. Works in place.</summary>
    public static void Master(Bus bus, double targetLufs, double ceilingDb = -1.8, double fadeOut = 0.6)
    {
        foreach (var ch in new[] { bus.L, bus.R })
        {
            var hp = Biquad.HighPass(32);
            for (int i = 0; i < ch.Length; i++) ch[i] = hp.Process(ch[i]);
        }
        var fade = Math.Min(bus.Length, (int)(fadeOut * Rate));
        for (int k = 0; k < fade; k++)
        {
            var g = 0.5 - 0.5 * Math.Cos(Math.PI * k / fade);
            var i = bus.Length - 1 - k;
            bus.L[i] *= g;
            bus.R[i] *= g;
        }

        // limiting lowers the loudness a little, so gain and limiter are applied in a few rounds
        double[] l = (double[])bus.L.Clone(), r = (double[])bus.R.Clone();
        double gain = 1;
        for (int round = 0; round < 6; round++)
        {
            var now = Loudness(bus);
            if (double.IsNegativeInfinity(now) || Math.Abs(targetLufs - now) < 0.05) break;
            gain *= Math.Pow(10, (targetLufs - now) / 20);
            for (int i = 0; i < l.Length; i++)
            {
                bus.L[i] = l[i] * gain;
                bus.R[i] = r[i] * gain;
            }
            Limit(bus, Math.Pow(10, ceilingDb / 20));
        }
    }

    /// <summary>Look-ahead peak limiter: the gain is already down when the peak arrives, so nothing is clipped.</summary>
    private static void Limit(Bus bus, double ceiling)
    {
        const int look = Rate * 5 / 1000;
        int n = bus.Length;
        var need = new double[n];
        for (int i = 0; i < n; i++)
        {
            var peak = Math.Max(Peak(bus.L, i), Peak(bus.R, i));
            need[i] = peak > ceiling ? ceiling / peak : 1;
        }

        // minimum over the next `look` samples, with a slow release …
        var gain = new double[n];
        var window = new LinkedList<int>();
        var release = 1 - Math.Exp(-1 / (0.09 * Rate));
        int next = 0;
        double g = 1;
        for (int i = 0; i < n; i++)
        {
            for (; next < n && next <= i + look; next++)
            {
                while (window.Last is { } last && need[last.Value] >= need[next]) window.RemoveLast();
                window.AddLast(next);
            }
            while (window.First!.Value < i) window.RemoveFirst();
            g = Math.Min(need[window.First!.Value], g + (1 - g) * release);
            gain[i] = g;
        }

        // … smoothed by a moving average of the same length
        double sum = look;
        for (int i = 0; i < n; i++)
        {
            sum += gain[i] - (i >= look ? gain[i - look] : 1);
            var smooth = sum / look;
            bus.L[i] *= smooth;
            bus.R[i] *= smooth;
        }
    }

    /// <summary>Sample peak including an estimate of the peak between this sample and the next one.</summary>
    private static double Peak(double[] x, int i)
    {
        var p = Math.Abs(x[i]);
        if (i == 0 || i + 2 >= x.Length) return p;
        return Math.Max(p, Math.Abs((9 * (x[i] + x[i + 1]) - x[i - 1] - x[i + 2]) / 16));
    }

    public static void WriteWav(string path, Bus bus)
    {
        using var w = new BinaryWriter(File.Create(path));
        var bytes = bus.Length * 4;
        w.Write(Encoding.ASCII.GetBytes("RIFF"));
        w.Write(36 + bytes);
        w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        w.Write(16);
        w.Write((short)1);          // PCM
        w.Write((short)2);          // stereo
        w.Write(Rate);
        w.Write(Rate * 4);
        w.Write((short)4);
        w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("data"));
        w.Write(bytes);
        for (int i = 0; i < bus.Length; i++)
        {
            w.Write(Pcm(bus.L[i]));
            w.Write(Pcm(bus.R[i]));
        }
    }

    private static short Pcm(double v) => (short)Math.Round(Math.Clamp(v, -1, 1) * 32767);
}
