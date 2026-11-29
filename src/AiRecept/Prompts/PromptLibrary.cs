using System.Text.RegularExpressions;
using AiRecept.Config;
using AiRecept.Core;

namespace AiRecept.Prompts;

/// <summary>
/// Prompt templates live as Markdown files in /prompts (versioned, editable without recompiling).
/// Placeholders use {{name}}. Every run snapshots the exact templates it used.
/// </summary>
public sealed class PromptLibrary
{
    public string Dir { get; }

    public PromptLibrary(string dir)
    {
        if (!Directory.Exists(dir)) throw new DirectoryNotFoundException($"Mapa s promptovima ne postoji: {dir}");
        Dir = dir;
    }

    public static string Locate(AppConfig cfg, string repoRoot)
    {
        var candidates = new[]
        {
            cfg.PromptsDir,
            Path.Combine(repoRoot, "prompts"),
            Path.Combine(AppContext.BaseDirectory, "prompts"),
        };
        return candidates.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c) && Directory.Exists(c))
               ?? throw new DirectoryNotFoundException("Mapa 'prompts' nije pronađena.");
    }

    public string Get(string name) => Files.ReadText(Path.Combine(Dir, name + ".md"));

    public string Render(string name, IReadOnlyDictionary<string, string> values)
    {
        var text = Get(name);
        text = Regex.Replace(text, @"\{\{\s*([a-z0-9_]+)\s*\}\}", m =>
            values.TryGetValue(m.Groups[1].Value, out var v)
                ? v
                : throw new KeyNotFoundException($"Prompt '{name}': nedostaje vrijednost za {{{{{m.Groups[1].Value}}}}}"));
        return text.Trim();
    }

    public void Snapshot(string destDir)
    {
        Directory.CreateDirectory(destDir);
        foreach (var f in Directory.GetFiles(Dir, "*.md"))
            File.Copy(f, Path.Combine(destDir, Path.GetFileName(f)), overwrite: true);
    }
}
