using System.Diagnostics;
using AiRecept.Images;
using AiRecept.Llm;
using AiRecept.Prompts;

namespace AiRecept.Core;

/// <summary>Shared services handed to every phase.</summary>
public sealed class PhaseServices
{
    public required LlmGateway Llm { get; init; }
    public required PromptLibrary Prompts { get; init; }
    public required IImageGenerator Images { get; init; }
}

/// <summary>
/// A recipe phase. Each phase documents its input → work → output and writes its result to its own folder,
/// so the run can stop and continue from any saved phase.
/// </summary>
public interface IPhase
{
    string Name { get; }
    string Title { get; }
    string Input { get; }
    string Work { get; }
    string Output { get; }
    /// <summary>Extra files (besides the previous phase's output) whose change must re-trigger this phase.</summary>
    IEnumerable<string> ExtraInputs(RunContext ctx) => Array.Empty<string>();
    IEnumerable<string> OutputFiles(RunContext ctx);
    Task RunAsync(RunContext ctx, PhaseServices services, CancellationToken ct);
}

public enum PipelineOutcome { Completed, WaitingForAgent, Failed }

public sealed class Pipeline
{
    private readonly RunContext _ctx;
    private readonly PhaseServices _services;
    private readonly IReadOnlyList<IPhase> _phases;

    public Pipeline(RunContext ctx, PhaseServices services, IReadOnlyList<IPhase> phases)
    {
        _ctx = ctx;
        _services = services;
        _phases = phases;
    }

    public async Task<PipelineOutcome> RunAsync(string? from, string? to, CancellationToken ct)
    {
        var forceFrom = from is null ? int.MaxValue : IndexOf(from);
        var stopAt = to is null ? _phases.Count - 1 : IndexOf(to);
        string previousOutputHash = "";

        for (int i = 0; i <= stopAt; i++)
        {
            var phase = _phases[i];
            var st = _ctx.Phase(phase.Name);
            var inputHash = ComputeInputHash(phase, previousOutputHash);
            var outputsExist = phase.OutputFiles(_ctx).All(File.Exists);

            if (i < forceFrom && st.Status == PhaseStatus.Done && st.InputHash == inputHash && outputsExist)
            {
                _ctx.Log.Info($"[{i}] {phase.Title}: već gotovo – nastavljam iz spremljenog stanja.");
                previousOutputHash = st.OutputHash;
                continue;
            }

            _ctx.Log.Step($"[{i}] {phase.Title}");
            _ctx.CurrentPhase = phase.Name;
            st.Status = PhaseStatus.Running;
            st.StartedAt = DateTimeOffset.Now;
            st.Executions++;
            _ctx.SaveState();

            var sw = Stopwatch.StartNew();
            var waitBefore = _services.Llm.WaitMs + _services.Images.WaitMs;
            try
            {
                await phase.RunAsync(_ctx, _services, ct);
            }
            catch (AgentResponsePendingException pending)
            {
                st.Status = PhaseStatus.Waiting;
                st.Message = $"Čeka odgovor agenta: {_ctx.Rel(pending.ResponseFile)}";
                _ctx.SaveState();
                PrintAgentInstructions(pending);
                return PipelineOutcome.WaitingForAgent;
            }
            catch (Exception ex)
            {
                st.Status = PhaseStatus.Failed;
                st.Message = ex.Message;
                _ctx.SaveState();
                _ctx.Log.Error($"{phase.Title} nije uspjela: {ex.Message}");
                if (Environment.GetEnvironmentVariable("AIRECEPT_DEBUG") == "1") _ctx.Log.Error(ex.ToString());
                return PipelineOutcome.Failed;
            }
            sw.Stop();

            st.Status = PhaseStatus.Done;
            st.FinishedAt = DateTimeOffset.Now;
            st.DurationMs = sw.ElapsedMilliseconds;
            st.WaitMs = _services.Llm.WaitMs + _services.Images.WaitMs - waitBefore;
            st.InputHash = inputHash;
            st.OutputHash = HashFiles(phase.OutputFiles(_ctx));
            st.Message = "";
            _ctx.SaveState();
            _ctx.Log.Ok($"{phase.Title} gotovo ({sw.Elapsed.TotalSeconds:0.0} s).");
            previousOutputHash = st.OutputHash;
        }

        _ctx.CurrentPhase = null;
        return PipelineOutcome.Completed;
    }

    private int IndexOf(string name)
    {
        var idx = _phases.ToList().FindIndex(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (idx < 0) throw new ArgumentException($"Nepoznata faza '{name}'. Faze: {string.Join(", ", _phases.Select(p => p.Name))}");
        return idx;
    }

    private string ComputeInputHash(IPhase phase, string previousOutputHash)
    {
        var parts = new List<string> { previousOutputHash, RunContext.ToolVersion };
        parts.AddRange(phase.ExtraInputs(_ctx).Select(f => File.Exists(f) ? Hashing.Sha256File(f) : "-"));
        return Hashing.Sha256(string.Join("|", parts));
    }

    public static string HashFiles(IEnumerable<string> files) =>
        Hashing.Sha256(string.Join("|", files.Select(f => File.Exists(f) ? Hashing.Sha256File(f) : "missing")));

    private void PrintAgentInstructions(AgentResponsePendingException p)
    {
        _ctx.Log.Warn("Recept je pauziran: potreban je odgovor modela (agent način).");
        _ctx.Log.Info($"  1) Pročitajte zahtjev:  {_ctx.Rel(p.RequestFile)}");
        _ctx.Log.Info($"  2) Zapišite JSON odgovor u: {_ctx.Rel(p.ResponseFile)}");
        _ctx.Log.Info("  3) Ponovno pokrenite istu naredbu – recept nastavlja od ove točke.");
    }
}
