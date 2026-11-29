using System.Text.Json.Nodes;

namespace AiRecept.Llm;

/// <summary>An image attached to an LLM request (vision input).</summary>
public sealed record LlmImage(string Path, string Label);

/// <summary>
/// One model call. <see cref="Context"/> is the large, stable part (brief, facts, analysis) that is
/// identical across calls of the same run, so the API provider marks it for prompt caching.
/// </summary>
public sealed class LlmRequest
{
    /// <summary>Unique, file-safe name inside the run, e.g. "04_create_post1".</summary>
    public required string Name { get; init; }
    public required string Phase { get; init; }
    public required string System { get; init; }
    /// <summary>Stable context shared by several calls (cached). May be empty.</summary>
    public string Context { get; init; } = "";
    /// <summary>The task for this specific call.</summary>
    public required string Task { get; init; }
    public IReadOnlyList<LlmImage> Images { get; init; } = Array.Empty<LlmImage>();
    /// <summary>JSON schema of the expected answer (structured output).</summary>
    public required JsonObject Schema { get; init; }
    public int? MaxTokens { get; init; }
}

public sealed class LlmUsage
{
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public long CacheReadTokens { get; set; }
    public long CacheCreationTokens { get; set; }
}

public sealed class LlmResult
{
    public required string Json { get; init; }
    public required string Provider { get; init; }
    public required string Model { get; init; }
    public LlmUsage Usage { get; init; } = new();
    public long DurationMs { get; init; }
    public bool FromCache { get; init; }
}

public interface ILlmProvider
{
    string Name { get; }
    string Model { get; }
    Task<LlmResult> CompleteAsync(LlmRequest request, string requestHash, CancellationToken ct);
}

/// <summary>Thrown by the agent bridge when a request was written and the answer is not there yet.</summary>
public sealed class AgentResponsePendingException : Exception
{
    public string RequestFile { get; }
    public string ResponseFile { get; }

    public AgentResponsePendingException(string requestFile, string responseFile)
        : base($"Waiting for an agent answer: read {requestFile} and write the JSON answer to {responseFile}, then re-run.")
    {
        RequestFile = requestFile;
        ResponseFile = responseFile;
    }
}
