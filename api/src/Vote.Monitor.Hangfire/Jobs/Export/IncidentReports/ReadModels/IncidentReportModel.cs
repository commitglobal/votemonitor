using System.Text.Json.Serialization;
using Ardalis.SmartEnum.SystemTextJson;
using Vote.Monitor.Hangfire.Jobs.Export.ReadModels;
using Vote.Monitor.Core.Models;
using Vote.Monitor.Domain.Entities.IncidentReportAggregate;
using Vote.Monitor.Domain.Entities.FormAnswerBase.Answers;

namespace Vote.Monitor.Hangfire.Jobs.Export.IncidentReports.ReadModels;

public class IncidentReportModel
{
    public Guid IncidentReportId { get; set; }

    [JsonConverter(typeof(SmartEnumNameConverter<IncidentReportFollowUpStatus, string>))]
    public IncidentReportFollowUpStatus FollowUpStatus { get; set; } = IncidentReportFollowUpStatus.NotApplicable;

    /// <summary>The exporting NGO's own follow-up status; the column falls back to the record's fixed value.</summary>
    public string? FollowUpStatusName { get; set; }

    /// <summary>The exporting NGO's labels on the record, A to Z.</summary>
    public string[] Labels { get; set; } = [];

    public Guid FormId { get; set; }
    public DateTime TimeSubmitted { get; set; }

    [JsonConverter(typeof(SmartEnumNameConverter<IncidentReportLocationType, string>))]
    public IncidentReportLocationType LocationType { get; set; } = IncidentReportLocationType.NotRelatedToAPollingStation;

    public string? LocationDescription { get; set; } = string.Empty;
    public string? Level1 { get; set; } = string.Empty;
    public string? Level2 { get; set; } = string.Empty;
    public string? Level3 { get; set; } = string.Empty;
    public string? Level4 { get; set; } = string.Empty;
    public string? Level5 { get; set; } = string.Empty;
    public string? Number { get; set; } = string.Empty;
    public string NgoName { get; set; } = default!;
    public Guid MonitoringObserverId { get; set; }
    public string DisplayName { get; set; } = default!;
    public string Email { get; set; } = default!;
    public string PhoneNumber { get; set; } = default!;
    public string[] Tags { get; set; } = [];
    /// <summary>The observer's own "mark as completed" flag.</summary>
    public bool IsCompleted { get; set; } = default!;

    /// <summary>Completed as exported: marked by the observer, or nothing shown left unanswered.</summary>
    public bool CompletedByRule { get; set; }
    public BaseAnswer[] Answers { get; set; } = [];
    public NoteModel[] Notes { get; set; } = [];
    public SubmissionAttachmentModel[] Attachments { get; set; } = [];
    public CommentModel[] Comments { get; set; } = [];
}
