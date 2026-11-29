namespace Feature.PollingStationCorrections.Models;

/// <summary>Metadata of a record a platform admin can move to another polling station. Never what was reported.</summary>
public record CorrectableRecordModel
{
    public required Guid Id { get; init; }
    public required string RecordType { get; init; }

    /// <summary>The monitoring NGO whose observer sent the record.</summary>
    public required Guid MonitoringNgoId { get; init; }

    /// <summary>The observer's membership in the round (<c>MonitoringObservers.Id</c>).</summary>
    public required Guid MonitoringObserverId { get; init; }
    public required string ObserverName { get; init; }
    public required string? ObserverEmail { get; init; }

    /// <summary>
    /// For form submissions, which of the observer's submissions of that form at that polling station this is, by creation
    /// (1 for PSI forms); null for quick reports and incident reports.
    /// </summary>
    public required int? SubmissionNumber { get; init; }

    /// <summary>For form submissions, how many submissions of that form the observer sent from that polling station; null otherwise.</summary>
    public int? SubmissionCount { get; init; }

    public required string NgoName { get; init; }
    public required string? FormCode { get; init; }
    public required string? FormName { get; init; }
    public required DateTime SubmittedAt { get; init; }
    public required StationRefModel PollingStation { get; init; }
    public required PollingStationCorrectionModel[] Corrections { get; init; }
}
