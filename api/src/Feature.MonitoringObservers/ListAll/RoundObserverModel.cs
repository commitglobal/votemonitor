namespace Feature.MonitoringObservers.ListAll;

/// <summary>An observer of a monitoring NGO in the round, as platform admins pick them to filter the records they correct.</summary>
public record RoundObserverModel
{
    /// <summary>The observer's membership in the round (<c>MonitoringObservers.Id</c>), what records name as their sender.</summary>
    public Guid Id { get; init; }
    public string DisplayName { get; init; } = string.Empty;
    public string? Email { get; init; }
    public Guid MonitoringNgoId { get; init; }
    public string NgoName { get; init; } = string.Empty;
}
