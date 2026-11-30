using Microsoft.Extensions.Configuration;

namespace AiRecept.Config;

/// <summary>
/// All tunable settings. Loaded from appsettings.json → appsettings.local.json (git-ignored) →
/// environment variables with prefix AIRECEPT_ (e.g. AIRECEPT_Llm__Provider=anthropic) → CLI flags.
/// API keys are NEVER stored in config files: they are read from ANTHROPIC_API_KEY / OPENAI_API_KEY / GEMINI_API_KEY.
/// </summary>
public sealed class AppConfig
{
    public LlmConfig Llm { get; set; } = new();
    public ImagesConfig Images { get; set; } = new();
    public ResearchConfig Research { get; set; } = new();
    public ReviewConfig Review { get; set; } = new();
    public InstagramConfig Instagram { get; set; } = new();
    public VideoConfig Video { get; set; } = new();
    /// <summary>Folder with prompt templates. Empty = auto-detect (repo /prompts or next to the executable).</summary>
    public string PromptsDir { get; set; } = "";
    public string RunsDir { get; set; } = "runs";

    public static AppConfig Load(string? baseDir = null)
    {
        baseDir ??= Directory.GetCurrentDirectory();
        var builder = new ConfigurationBuilder()
            .SetBasePath(baseDir)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.local.json", optional: true)
            .AddEnvironmentVariables("AIRECEPT_");
        var cfg = new AppConfig();
        builder.Build().Bind(cfg);
        return cfg;
    }
}

public sealed class LlmConfig
{
    /// <summary>anthropic = Claude Messages API (needs ANTHROPIC_API_KEY); agent = file bridge for Claude Code / any chat UI.</summary>
    public string Provider { get; set; } = "anthropic";
    public string Model { get; set; } = "claude-opus-5-5";
    /// <summary>low | medium | high | xhigh | max (Claude Opus 5.5 defaults to medium on the API, so we set it explicitly).</summary>
    public string Effort { get; set; } = "high";
    public int MaxTokens { get; set; } = 32000;
    /// <summary>Server-side refusal fallback (beta). Recommended default for Claude Opus 5.5.</summary>
    public bool ServerSideFallback { get; set; } = true;
    /// <summary>Label recorded in the manifest when the agent bridge is used (which model answered).</summary>
    public string AgentModelLabel { get; set; } = "claude-opus-5-5 via Claude Code (agent bridge)";
    /// <summary>Longest image edge sent to the model (px). Keeps vision requests small and cheap.</summary>
    public int MaxImageEdge { get; set; } = 1280;
}

public sealed class ImagesConfig
{
    /// <summary>procedural (no key, brand-safe) | openai | gemini | manual (file bridge: you generate the image anywhere and drop it in).</summary>
    public string Provider { get; set; } = "procedural";
    public string OpenAiModel { get; set; } = "gpt-image-1";
    public string OpenAiQuality { get; set; } = "high";
    public string GeminiModel { get; set; } = "gemini-2.5-flash-image";
}

public sealed class ResearchConfig
{
    public string UserAgent { get; set; } =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36 AiRecept/1.0";
    public int MaxImagesPerProduct { get; set; } = 8;
    public int MaxFaqPerProduct { get; set; } = 8;
    public bool DownloadGoogleFonts { get; set; } = true;
    public int[] FontWeights { get; set; } = { 400, 500, 600, 700, 800, 900 };
    public int TimeoutSeconds { get; set; } = 30;
}

public sealed class ReviewConfig
{
    /// <summary>How many automatic review → revise → re-render rounds per post.</summary>
    public int MaxIterations { get; set; } = 2;
    /// <summary>Ask a human to approve (interactive console). Without a TTY, approvals are read from 05_review/human_feedback.json.</summary>
    public bool RequireHumanApproval { get; set; } = true;
    public double MinContrastRatio { get; set; } = 4.5;
    public double MinContrastRatioLargeText { get; set; } = 3.0;
    /// <summary>Words that must never appear unless literally present in a verified fact (health/absolute claims).</summary>
    public string[] RiskyTerms { get; set; } =
    {
        "liječi", "lijek", "izliječ", "garantira", "zajamčen", "100% prirodn", "bez nuspojava",
        "mršavljenje", "sagorijeva", "detoks", "najbolji na svijetu", "klinički dokazan", "imunitet",
    };
}

public sealed class InstagramConfig
{
    public int MaxHashtags { get; set; } = 5;
    public int MaxCaptionChars { get; set; } = 2200;
    public int HookMaxChars { get; set; } = 125;
    public int MaxCarouselSlides { get; set; } = 20;
}

public sealed class VideoConfig
{
    public bool Enabled { get; set; } = true;
    public string FfmpegPath { get; set; } = "ffmpeg";
    public int Fps { get; set; } = 30;
    public int Crf { get; set; } = 18;
    /// <summary>Reel sound on/off (AAC stereo).</summary>
    public bool Audio { get; set; } = true;
    /// <summary>Own licensed track (wav/mp3/m4a). Empty = original track composed in code (Audio/Soundtrack.cs), cuts on the beat.</summary>
    public string AudioPath { get; set; } = "";
    /// <summary>Integrated loudness of the finished reel.</summary>
    public double LoudnessLufs { get; set; } = -14;
}
