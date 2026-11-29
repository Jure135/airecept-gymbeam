using AiRecept.Config;
using AiRecept.Core;

namespace AiRecept.Llm;

/// <summary>
/// "Agent bridge": instead of calling an API, the request is written to llm/NAME.request.md and the run
/// pauses. Any capable model can answer it – Claude Code (recommended: it can open the attached images),
/// Claude.ai, ChatGPT … – by writing the JSON answer to llm/NAME.response.json. Re-running the
/// pipeline continues exactly where it stopped. This makes the recipe runnable without an API key and
/// keeps a complete, human-readable trace of every prompt and answer.
/// </summary>
public sealed class AgentProvider : ILlmProvider
{
    private readonly LlmConfig _cfg;
    private readonly string _llmDir;

    public AgentProvider(LlmConfig cfg, string llmDir)
    {
        _cfg = cfg;
        _llmDir = llmDir;
    }

    public string Name => "agent";
    public string Model => _cfg.AgentModelLabel;

    public Task<LlmResult> CompleteAsync(LlmRequest request, string requestHash, CancellationToken ct)
    {
        var responsePath = Path.Combine(_llmDir, request.Name + ".response.json");
        if (!File.Exists(responsePath))
            throw new AgentResponsePendingException(Path.Combine(_llmDir, request.Name + ".request.md"), responsePath);

        var raw = Files.ReadText(responsePath);
        return Task.FromResult(new LlmResult
        {
            Json = Json.ExtractJsonObject(raw),
            Provider = Name,
            Model = Model,
            DurationMs = 0,
        });
    }
}
