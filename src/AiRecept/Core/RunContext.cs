using AiRecept.Config;
using Spectre.Console;

namespace AiRecept.Core;

public enum PhaseStatus { Pending, Running, Waiting, Done, Failed }

/// <summary>run.json – the resumable state of one recipe execution.</summary>
public sealed class RunState
{
    public string RunId { get; set; } = "";
    public string ToolVersion { get; set; } = RunContext.ToolVersion;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public Dictionary<string, string> Settings { get; set; } = new();
    public List<PhaseState> Phases { get; set; } = new();
    public List<LlmCallRecord> LlmCalls { get; set; } = new();
    public List<GenerationRecord> Generations { get; set; } = new();
}

public sealed class PhaseState
{
    public string Name { get; set; } = "";
    public PhaseStatus Status { get; set; } = PhaseStatus.Pending;
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    /// <summary>Total wall-clock time of the last successful execution.</summary>
    public long DurationMs { get; set; }
    /// <summary>Time spent waiting for models / image generators / agent answers (not "work").</summary>
    public long WaitMs { get; set; }
    public string InputHash { get; set; } = "";
    public string OutputHash { get; set; } = "";
    public int Executions { get; set; }
    public string Message { get; set; } = "";
}

public sealed class LlmCallRecord
{
    public string Name { get; set; } = "";
    public string Phase { get; set; } = "";
    public string Provider { get; set; } = "";
    public string Model { get; set; } = "";
    public string RequestHash { get; set; } = "";
    /// <summary>ok | cached | pending | failed</summary>
    public string Status { get; set; } = "";
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public long CacheReadTokens { get; set; }
    public long CacheCreationTokens { get; set; }
    public long DurationMs { get; set; }
    public DateTimeOffset IssuedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}

public sealed class GenerationRecord
{
    public string Name { get; set; } = "";
    /// <summary>render | video | image_api | cutout</summary>
    public string Kind { get; set; } = "";
    public string Provider { get; set; } = "";
    public long DurationMs { get; set; }
    public DateTimeOffset At { get; set; }
}

/// <summary>Everything a phase needs: paths, config, state and logging.</summary>
public sealed class RunContext
{
    public const string ToolVersion = "1.0.0";

    public static readonly string[] PhaseOrder = { "brief", "research", "analysis", "plan", "create", "review", "deliver" };

    public string RunId { get; }
    public string RunDir { get; }
    public string RepoRoot { get; }
    public AppConfig Config { get; }
    public RunState State { get; private set; }
    public Logger Log { get; }
    public bool Interactive { get; set; }
    public bool AutoApprove { get; set; }
    public string? CurrentPhase { get; set; }

    public RunContext(string runDir, string repoRoot, AppConfig config)
    {
        RunDir = Path.GetFullPath(runDir);
        RunId = Path.GetFileName(RunDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        RepoRoot = repoRoot;
        Config = config;
        Directory.CreateDirectory(RunDir);
        Log = new Logger(Path.Combine(RunDir, "logs", "run.log"));
        State = Json.TryLoad<RunState>(StatePath) ?? NewState();
        EnsurePhases();
    }

    public string StatePath => Path.Combine(RunDir, "run.json");
    public string BriefDir => Dir("00_brief");
    public string ResearchDir => Dir("01_research");
    public string AnalysisDir => Dir("02_analysis");
    public string PlanDir => Dir("03_plan");
    public string CreateDir => Dir("04_create");
    public string ReviewDir => Dir("05_review");
    public string DeliveryDir => Dir("06_delivery");
    public string LlmDir => Dir("llm");

    public string Dir(string name)
    {
        var d = Path.Combine(RunDir, name);
        Directory.CreateDirectory(d);
        return d;
    }

    public string Abs(string runRelative) => Path.GetFullPath(Path.Combine(RunDir, runRelative));
    public string Rel(string absolute) => Files.Rel(RunDir, absolute);

    public PhaseState Phase(string name) => State.Phases.First(p => p.Name == name);

    public void SaveState()
    {
        State.UpdatedAt = DateTimeOffset.Now;
        Json.Save(StatePath, State);
    }

    public void RecordGeneration(string name, string kind, string provider, long ms)
    {
        State.Generations.Add(new GenerationRecord { Name = name, Kind = kind, Provider = provider, DurationMs = ms, At = DateTimeOffset.Now });
    }

    private RunState NewState() => new()
    {
        RunId = RunId,
        CreatedAt = DateTimeOffset.Now,
        UpdatedAt = DateTimeOffset.Now,
    };

    private void EnsurePhases()
    {
        foreach (var name in PhaseOrder)
            if (State.Phases.All(p => p.Name != name)) State.Phases.Add(new PhaseState { Name = name });
        State.Phases = State.Phases.OrderBy(p => Array.IndexOf(PhaseOrder, p.Name)).ToList();
    }
}

/// <summary>Console (Spectre) + file logger.</summary>
public sealed class Logger
{
    private readonly string _file;
    private readonly object _lock = new();

    public Logger(string file)
    {
        _file = file;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    }

    public void Info(string msg) => Write("INFO", msg, "grey");
    public void Step(string msg) => Write("STEP", msg, "deepskyblue1");
    public void Ok(string msg) => Write(" OK ", msg, "green");
    public void Warn(string msg) => Write("WARN", msg, "yellow");
    public void Error(string msg) => Write("FAIL", msg, "red");

    private void Write(string level, string msg, string color)
    {
        lock (_lock)
        {
            AnsiConsole.MarkupLine($"[{color}]{level}[/] {Markup.Escape(msg)}");
            File.AppendAllText(_file, $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} {level} {msg}{Environment.NewLine}");
        }
    }
}
