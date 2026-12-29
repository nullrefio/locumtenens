using NodaTime;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.AdminHirehub.Models;

/// <summary>One stage of a sync (users, candidates, jobs or applications) and its running tally.</summary>
[ReadOnly(true)]
public class AdminHirehubStageModel : AbstractValidatableModel, IModel
{
    [Required] public bool Started { get; internal set; }
    [Required] public bool Finished { get; internal set; }
    [Required] public int Planned { get; internal set; }
    [Required] public int Created { get; internal set; }
    [Required] public int Updated { get; internal set; }
    [Required] public int Unchanged { get; internal set; }
    [Required] public int Skipped { get; internal set; }
    [Required] public int Failed { get; internal set; }

    /// <summary>Users only: how many people HireHub emailed a set-password link.</summary>
    [Required] public int InvitesSent { get; internal set; }

    /// <summary>Candidates only.</summary>
    [Required] public int ResumesUploaded { get; internal set; }

    /// <summary>When the stage began; null until it has.</summary>
    [LocalDateTimeRange]
    public LocalDateTime? StartedTimestamp { get; internal set; }

    /// <summary>When the stage ended; null while it is still going (or if the run died mid-stage).</summary>
    [LocalDateTimeRange]
    public LocalDateTime? FinishedTimestamp { get; internal set; }
}

/// <summary>One record HireHub refused.</summary>
[ReadOnly(true)]
public class AdminHirehubFailureModel : AbstractValidatableModel, IModel
{
    [Required] [MaxLength(30)] public string Stage { get; internal set; } = string.Empty;
    [Required] public Guid EntityId { get; internal set; }
    [MaxLength(100)] public string? Code { get; internal set; }
    [MaxLength(1000)] public string? Message { get; internal set; }
}

/// <summary>One run of the sync, from the request to the last record.</summary>
[ReadOnly(true)]
public class AdminHirehubSyncModel : AbstractValidatableModel, IModel
{
    [Required] public Guid Id { get; internal set; }

    [Required]
    [EnumDataType(typeof(HirehubSyncStatusConstants))]
    public HirehubSyncStatusConstants Status { get; internal set; }

    /// <summary>The seat that asked for it; null for an automatic run (or when that seat is gone).</summary>
    [MaxLength(300)]
    public string? RequestedBy { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? Since { get; internal set; }

    [LocalDateTimeRange]
    [Required] public LocalDateTime RequestedTimestamp { get; internal set; }
    [LocalDateTimeRange]
    public LocalDateTime? StartedTimestamp { get; internal set; }
    [LocalDateTimeRange]
    public LocalDateTime? FinishedTimestamp { get; internal set; }

    [MaxLength(30)]
    public string? Stage { get; internal set; }

    [MaxLength(1000)]
    public string? Message { get; internal set; }

    [Required] public AdminHirehubStageModel Users { get; internal set; } = new();
    [Required] public AdminHirehubStageModel Candidates { get; internal set; } = new();
    [Required] public AdminHirehubStageModel Jobs { get; internal set; } = new();
    [Required] public AdminHirehubStageModel Applications { get; internal set; } = new();

    /// <summary>The first few records HireHub refused; the full count is in each stage's <c>Failed</c>.</summary>
    [Required] public List<AdminHirehubFailureModel> Failures { get; internal set; } = [];
}
