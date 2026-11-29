using System.Net;
using AiRecept.Config;
using AiRecept.Core;

namespace AiRecept.Research;

public sealed record FetchResult(string Url, string FinalUrl, int Status, string Body, string ContentType)
{
    public bool Ok => Status is >= 200 and < 300;
}

/// <summary>Polite HTTP client: one browser-like UA, compression, timeouts, local cache per run.</summary>
public sealed class WebFetcher : IDisposable
{
    private readonly HttpClient _http;
    private readonly string _cacheDir;
    private readonly Logger _log;

    public WebFetcher(ResearchConfig cfg, string cacheDir, Logger log)
    {
        _cacheDir = cacheDir;
        _log = log;
        Directory.CreateDirectory(cacheDir);
        var handler = new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            AllowAutoRedirect = true,
        };
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(cfg.TimeoutSeconds) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(cfg.UserAgent);
        _http.DefaultRequestHeaders.AcceptLanguage.ParseAdd("hr-HR,hr;q=0.9,en;q=0.7");
    }

    public async Task<FetchResult> GetTextAsync(string url, CancellationToken ct, string? userAgent = null)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            if (userAgent is not null)
            {
                req.Headers.UserAgent.Clear();
                req.Headers.TryAddWithoutValidation("User-Agent", userAgent);
            }
            using var resp = await _http.SendAsync(req, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            var final = resp.RequestMessage?.RequestUri?.ToString() ?? url;
            var ctype = resp.Content.Headers.ContentType?.MediaType ?? "";
            var cacheFile = Path.Combine(_cacheDir, Files.SafeName(new Uri(url).Host + new Uri(url).AbsolutePath) + ".txt");
            if (body.Length < 8_000_000) await File.WriteAllTextAsync(cacheFile, body, ct);
            return new FetchResult(url, final, (int)resp.StatusCode, body, ctype);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _log.Warn($"Dohvat nije uspio: {url} ({ex.GetType().Name}: {ex.Message})");
            return new FetchResult(url, url, 0, "", "");
        }
    }

    public async Task<bool> DownloadAsync(string url, string path, CancellationToken ct)
    {
        try
        {
            using var resp = await _http.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode)
            {
                _log.Warn($"Preuzimanje {url} → HTTP {(int)resp.StatusCode}");
                return false;
            }
            var bytes = await resp.Content.ReadAsByteArrayAsync(ct);
            Files.WriteBytesAtomic(path, bytes);
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            _log.Warn($"Preuzimanje nije uspjelo: {url} ({ex.Message})");
            return false;
        }
    }

    public void Dispose() => _http.Dispose();
}
