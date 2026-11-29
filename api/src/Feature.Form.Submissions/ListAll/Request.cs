using Vote.Monitor.Core.Models;
namespace Feature.Form.Submissions.ListAll;

public class Request : BaseSortPaginatedRequest
{
    public Guid ElectionRoundId { get; set; }

    [QueryParam] public string? SearchText { get; set; }

    /// <summary>Part of the submission's id, case-insensitive.</summary>
    [QueryParam] public string? IdFilter { get; set; }

    // Each level filter keeps the submissions matching any of its values (repeat the key for several).
    [QueryParam] public string[]? Level1Filter { get; set; }
    [QueryParam] public string[]? Level2Filter { get; set; }
    [QueryParam] public string[]? Level3Filter { get; set; }
    [QueryParam] public string[]? Level4Filter { get; set; }
    [QueryParam] public string[]? Level5Filter { get; set; }

    [QueryParam] public Guid? MonitoringNgoId { get; set; }
    [QueryParam] public Guid? FormId { get; set; }

    [QueryParam] public bool? IsCompleted { get; set; }
    [QueryParam] public DateTime? FromDateFilter { get; set; }
    [QueryParam] public DateTime? ToDateFilter { get; set; }
}
