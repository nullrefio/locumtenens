namespace Nullref.LocumTenens.Integrations.Hirehub.Models;

/// <summary>What the Admin screen may know about the HireHub connection. Never the token itself.</summary>
public sealed class HirehubConnectionStatus
{
    public HirehubTokenSourceConstants TokenSource { get; init; }

    /// <summary>The last four characters of the stored token, so an admin can tell which one is saved.</summary>
    public string? TokenHint { get; init; }

    public DateTime? TokenSavedTimestamp { get; init; }

    /// <summary>The effective kill switch: a stored token's switch, else <c>Hirehub:Enabled</c>.</summary>
    public bool IsEnabled { get; init; }

    /// <summary>A token, the switch on and a usable base URL: a sync would actually send.</summary>
    public bool IsConfigured { get; init; }

    public string BaseUrl { get; init; } = string.Empty;
}

/// <summary>The outcome of asking HireHub "who am I?" with the saved token.</summary>
public sealed class HirehubConnectionTest
{
    public bool Succeeded { get; init; }

    /// <summary>The HireHub integration client the token belongs to (the company's name there).</summary>
    public string? ClientName { get; init; }

    public string? TokenName { get; init; }

    public DateTime? TokenExpiresAt { get; init; }

    /// <summary>Why it failed, or null on success.</summary>
    public string? Message { get; init; }

    /// <summary>HireHub's machine-readable error code, when it sent one.</summary>
    public string? Code { get; init; }
}

/// <summary>One stage's running tally, as stored in <c>HirehubSyncRun.ResultJson</c>.</summary>
public sealed class HirehubStageProgress
{
    public bool Started { get; set; }
    public bool Finished { get; set; }
    public int Planned { get; set; }
    public int Created { get; set; }
    public int Updated { get; set; }
    public int Unchanged { get; set; }
    public int Skipped { get; set; }
    public int Failed { get; set; }

    /// <summary>Users only.</summary>
    public int InvitesSent { get; set; }

    /// <summary>Candidates only.</summary>
    public int ResumesUploaded { get; set; }

    /// <summary>When the stage began (UTC); null until it has.</summary>
    public DateTime? StartedTimestamp { get; set; }

    /// <summary>When the stage ended (UTC), i.e. when the next one began or the run finished; null while it is still going.</summary>
    public DateTime? FinishedTimestamp { get; set; }
}

/// <summary>One record HireHub refused.</summary>
public sealed class HirehubRunFailure
{
    public string Stage { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public string? Code { get; set; }
    public string? Message { get; set; }
}

/// <summary>The whole progress picture of a run, serialized into <c>HirehubSyncRun.ResultJson</c>.</summary>
public sealed class HirehubRunProgress
{
    public const int MaxRecordedFailures = 25;

    public HirehubStageProgress Users { get; set; } = new();
    public HirehubStageProgress Candidates { get; set; } = new();
    public HirehubStageProgress Jobs { get; set; } = new();
    public HirehubStageProgress Applications { get; set; } = new();
    public List<HirehubRunFailure> Failures { get; set; } = [];
}
