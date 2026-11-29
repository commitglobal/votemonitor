using Vote.Monitor.Core.Models;

namespace Feature.MonitoringObservers.ListAll;

public class Request : BaseSortPaginatedRequest
{
    public Guid ElectionRoundId { get; set; }

    /// <summary>Part of the observer's name, email or id (round membership or observer account), case-insensitive.</summary>
    [QueryParam] public string? SearchText { get; set; }

    /// <summary>Only these observers, by round membership (repeat the key for several).</summary>
    [QueryParam] public Guid[]? MonitoringObserverId { get; set; }

    /// <summary>Only observers of any of these monitoring NGOs (repeat the key for several).</summary>
    [QueryParam] public Guid[]? MonitoringNgoId { get; set; }
}
