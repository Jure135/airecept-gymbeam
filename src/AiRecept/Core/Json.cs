using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace AiRecept.Core;

/// <summary>
/// Central JSON settings. All phase artefacts use snake_case JSON so that they are readable,
/// diff-friendly and identical to the shape the LLM is asked to produce.
/// </summary>
public static class Json
{
    public static readonly JsonSerializerOptions Options = Create(indented: true);
    public static readonly JsonSerializerOptions Compact = Create(indented: false);

    private static JsonSerializerOptions Create(bool indented)
    {
        var o = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            WriteIndented = indented,
            // Keep Croatian diacritics (č, ć, đ, š, ž) and € readable in files.
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            PropertyNameCaseInsensitive = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
        };
        o.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower));
        return o;
    }

    public static string Serialize<T>(T value, bool indented = true) =>
        JsonSerializer.Serialize(value, indented ? Options : Compact);

    public static T Deserialize<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, Options)
        ?? throw new InvalidDataException($"JSON could not be deserialized to {typeof(T).Name}.");

    public static T Load<T>(string path) => Deserialize<T>(File.ReadAllText(path, Encoding.UTF8));

    public static T? TryLoad<T>(string path) where T : class =>
        File.Exists(path) ? Load<T>(path) : null;

    /// <summary>Atomic save (write temp file, then replace) so an interrupted run never leaves half a file.</summary>
    public static void Save<T>(string path, T value) => Files.WriteAtomic(path, Readable(Serialize(value)));

    private static readonly System.Text.RegularExpressions.Regex SurrogatePair =
        new(@"(?<!\\)\\u(D[89AB][0-9A-F]{2})\\u(D[C-F][0-9A-F]{2})", System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>
    /// System.Text.Json always escapes emoji (non-BMP) as 😉 surrogate pairs. For files people read
    /// (specs, answers) we turn them back into real characters – valid JSON either way. Prompt hashing uses
    /// <see cref="Serialize{T}"/> unchanged.
    /// </summary>
    public static string Readable(string json) =>
        SurrogatePair.Replace(json, m => char.ConvertFromUtf32(char.ConvertToUtf32(
            (char)Convert.ToInt32(m.Groups[1].Value, 16), (char)Convert.ToInt32(m.Groups[2].Value, 16))));

    public static JsonNode? ParseNode(string json) =>
        JsonNode.Parse(json, documentOptions: new JsonDocumentOptions
        {
            CommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        });

    /// <summary>
    /// Extracts the first JSON object from model text (tolerates ```json fences and prose around it).
    /// </summary>
    public static string ExtractJsonObject(string text)
    {
        var t = text.Trim();
        var fence = t.IndexOf("```", StringComparison.Ordinal);
        if (fence >= 0)
        {
            var start = t.IndexOf('\n', fence);
            var end = t.LastIndexOf("```", StringComparison.Ordinal);
            if (start > 0 && end > start) t = t[(start + 1)..end].Trim();
        }

        var first = t.IndexOf('{');
        var last = t.LastIndexOf('}');
        if (first < 0 || last <= first) throw new InvalidDataException("No JSON object found in the model output.");
        return t[first..(last + 1)];
    }
}

public static class Hashing
{
    public static string Sha256(string text)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(text));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static string Sha256File(string path)
    {
        using var s = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(s)).ToLowerInvariant();
    }

    public static string Short(string hash) => hash.Length > 12 ? hash[..12] : hash;
}

public static class Files
{
    public static void WriteAtomic(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(tmp, path, overwrite: true);
    }

    public static void WriteBytesAtomic(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tmp = path + ".tmp";
        File.WriteAllBytes(tmp, bytes);
        File.Move(tmp, path, overwrite: true);
    }

    public static string ReadText(string path) => File.ReadAllText(path, Encoding.UTF8);

    /// <summary>Relative path with forward slashes (portable in reports/HTML).</summary>
    public static string Rel(string fromDir, string path) =>
        Path.GetRelativePath(fromDir, path).Replace('\\', '/');

    public static string SafeName(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in s.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(c) && c < 128) sb.Append(c);
            else if (c is ' ' or '-' or '_' or '.') sb.Append('-');
        }
        var r = sb.ToString().Trim('-');
        while (r.Contains("--")) r = r.Replace("--", "-");
        return string.IsNullOrEmpty(r) ? "x" : r;
    }

    public static void CopyDirectory(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        foreach (var f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
        foreach (var d in Directory.GetDirectories(src)) CopyDirectory(d, Path.Combine(dst, Path.GetFileName(d)));
    }
}
