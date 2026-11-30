namespace AiRecept.Audio;

/// <summary>
/// Scene lengths of a reel on a frame grid and (normally) on the beat of its soundtrack, so every cut lands on a
/// beat. The spec's durations are only nudged (≤ <see cref="MaxNudge"/> s); if that is not possible they stay exact.
/// </summary>
public sealed class ReelTiming
{
    /// <summary>Largest change of a scene's planned duration (seconds).</summary>
    public const double MaxNudge = 0.3;

    // the unit is half a bar (2 beats): 0.80–1.20 s = 150–100 BPM
    private const double MinUnit = 0.80, MaxUnit = 1.20;

    private readonly int[] _startFrames;

    private ReelTiming(int fps, double beat, bool onBeat, IEnumerable<double> sceneEnds)
    {
        Fps = fps;
        Beat = beat;
        OnBeat = onBeat;
        _startFrames = sceneEnds.Select(t => (int)Math.Round(t * fps)).Prepend(0).ToArray();
    }

    public int Fps { get; }
    /// <summary>Length of one beat in seconds.</summary>
    public double Beat { get; }
    public double Bpm => 60 / Beat;
    /// <summary>True when the scene cuts were aligned with the beat.</summary>
    public bool OnBeat { get; }
    public int Scenes => _startFrames.Length - 1;
    public int TotalFrames => _startFrames[^1];
    public double Total => TotalFrames / (double)Fps;
    public double Start(int scene) => _startFrames[scene] / (double)Fps;
    public double Duration(int scene) => (_startFrames[scene + 1] - _startFrames[scene]) / (double)Fps;

    /// <summary>Index of the scene that is on screen in the given frame.</summary>
    public int SceneAt(int frame)
    {
        for (int i = Scenes - 1; i > 0; i--)
            if (frame >= _startFrames[i]) return i;
        return 0;
    }

    /// <summary>Planned durations, only rounded to whole frames (used with an external track or without sound).</summary>
    public static ReelTiming Exact(IReadOnlyList<double> planned, int fps) => new(fps, 0.5, false, Ends(planned));

    /// <summary>Finds the tempo whose half-bars fit the planned durations best; cuts on bar lines are preferred.</summary>
    public static ReelTiming OnTheBeat(IReadOnlyList<double> planned, int fps)
    {
        double bestCost = double.MaxValue, bestUnit = 1;
        int[] bestCounts = Array.Empty<int>();
        for (var candidate = MinUnit; candidate <= MaxUnit + 1e-9; candidate += 0.002)
        {
            var counts = planned.Select(d => Math.Max(1, (int)Math.Round(d / candidate))).ToArray();
            // least-squares tempo for these counts
            var unit = Math.Clamp(planned.Zip(counts, (d, n) => d * n).Sum() / counts.Sum(n => (double)n * n), MinUnit, MaxUnit);
            var cost = planned.Zip(counts, (d, n) => Math.Pow(d - n * unit, 2)).Sum();
            int position = 0;
            foreach (var n in counts.SkipLast(1))
                if ((position += n) % 2 != 0) cost += 0.02; // cut in the middle of a bar
            if (cost < bestCost - 1e-9) (bestCost, bestUnit, bestCounts) = (cost, unit, counts);
        }
        var snapped = bestCounts.Select(n => n * bestUnit).ToArray();
        var fits = planned.Zip(snapped, (a, b) => Math.Abs(a - b)).All(d => d <= MaxNudge);
        return new ReelTiming(fps, bestUnit / 2, fits, Ends(fits ? snapped : planned));
    }

    private static IEnumerable<double> Ends(IReadOnlyList<double> durations)
    {
        double t = 0;
        foreach (var d in durations) yield return t += d;
    }
}
