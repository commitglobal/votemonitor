using System.Text.Json.Serialization;
using Ardalis.SmartEnum.SystemTextJson;
using Vote.Monitor.Core.Models;
using Vote.Monitor.Domain.Entities.FormAnswerBase.Answers;
using Vote.Monitor.Domain.Entities.FormSubmissionAggregate;
using Vote.Monitor.Hangfire.Jobs.Export.ReadModels;

namespace Vote.Monitor.Hangfire.Jobs.Export.FormSubmissions.ReadModels;

public class SubmissionModel
{
    public Guid SubmissionId { get; init; }
    public int SubmissionNumber { get; set; }

    [JsonConverter(typeof(SmartEnumNameConverter<SubmissionFollowUpStatus, string>))]
    public SubmissionFollowUpStatus FollowUpStatus { get; set; }

    /// <summary>The exporting NGO's own follow-up status; the column falls back to the record's fixed value.</summary>
    public string? FollowUpStatusName { get; set; }

    /// <summary>The exporting NGO's labels on the record, A to Z.</summary>
    public string[] Labels { get; set; } = [];

    public Guid FormId { get; set; }
    public DateTime TimeSubmitted { get; init; }
    public string Level1 { get; init; } = default!;
    public string Level2 { get; init; } = default!;
    public string Level3 { get; init; } = default!;
    public string Level4 { get; init; } = default!;
    public string Level5 { get; init; } = default!;
    public string Number { get; init; } = default!;
    public Guid MonitoringObserverId { get; init; }
    public string NgoName { get; init; } = default!;
    public string DisplayName { get; init; } = default!;
    public string Email { get; init; } = default!;
    public string PhoneNumber { get; init; } = default!;
    public string[] Tags { get; init; } = [];
    /// <summary>Marked completed by the observer, or nothing shown left unanswered.</summary>
    public bool Completed { get; init; }
    public BaseAnswer[] Answers { get; init; }
    public NoteModel[] Notes { get; init; }
    public SubmissionAttachmentModel[] Attachments { get; init; }
    public CommentModel[] Comments { get; set; } = [];
}
