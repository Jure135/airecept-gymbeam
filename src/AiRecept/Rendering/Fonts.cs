using SkiaSharp;

namespace AiRecept.Rendering;

/// <summary>
/// Resolves typefaces by weight: the brand font downloaded in the research phase first, then a sensible
/// system fallback (Segoe UI on Windows, Helvetica/Arial on macOS, DejaVu/Liberation on Linux).
/// </summary>
public sealed class FontSet : IDisposable
{
    private readonly Dictionary<int, SKTypeface> _byWeight = new();
    private readonly List<SKTypeface> _owned = new();
    public string FamilyName { get; }
    public bool UsingBrandFont { get; }

    public FontSet(IReadOnlyDictionary<string, string> files, string family)
    {
        foreach (var (w, path) in files)
        {
            if (!int.TryParse(w, out var weight) || !File.Exists(path)) continue;
            var tf = SKTypeface.FromFile(path);
            if (tf is null) continue;
            _byWeight[weight] = tf;
            _owned.Add(tf);
        }
        UsingBrandFont = _byWeight.Count > 0;
        FamilyName = UsingBrandFont ? family : FallbackFamily();
    }

    private readonly Dictionary<int, SKTypeface> _fallbackCache = new();

    public SKTypeface Get(int weight)
    {
        if (UsingBrandFont)
        {
            var best = _byWeight.Keys.OrderBy(k => Math.Abs(k - weight)).ThenByDescending(k => k).First();
            return _byWeight[best];
        }
        if (_fallbackCache.TryGetValue(weight, out var cached)) return cached;
        var style = new SKFontStyle((SKFontStyleWeight)weight, SKFontStyleWidth.Normal, SKFontStyleSlant.Upright);
        var tf = SKFontManager.Default.MatchFamily(FamilyName, style) ?? SKTypeface.Default;
        _fallbackCache[weight] = tf;
        return tf;
    }

    private static string FallbackFamily()
    {
        foreach (var name in new[] { "Inter", "Segoe UI", "Helvetica Neue", "Arial", "DejaVu Sans", "Liberation Sans" })
        {
            using var tf = SKFontManager.Default.MatchFamily(name);
            if (tf is not null && string.Equals(tf.FamilyName, name, StringComparison.OrdinalIgnoreCase)) return name;
        }
        return SKTypeface.Default.FamilyName;
    }

    public void Dispose()
    {
        foreach (var tf in _owned) tf.Dispose();
    }
}
