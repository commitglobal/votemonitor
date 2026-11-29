using Module.Answers.Models;
using Vote.Monitor.Core.Models;

namespace Module.Answers.Responses;

/// <summary>
/// One answer to a question of a form, with the record it came from (a form submission, an incident report or a
/// citizen report), who sent it (not for citizen reports), where, and the notes and media left on that question in it.
/// </summary>
public record QuestionResponseModel
{
    /// <summary>The record's id: the form submission's, incident report's or citizen report's.</summary>
    public Guid SubmissionId { get; init; }

    public DateTime TimeSubmitted { get; init; }

    /// <summary>Not set for citizen reports.</summary>
    public Guid? MonitoringObserverId { get; init; }

    /// <summary>Not set for citizen reports; anonymised for other coalition members' observers like in the lists.</summary>
    public string? ObserverName { get; init; }

    public string? Level1 { get; init; }
    public string? Level2 { get; init; }
    public string? Level3 { get; init; }
    public string? Level4 { get; init; }
    public string? Level5 { get; init; }

    /// <summary>The polling station's number; not set for citizen reports.</summary>
    public string? Number { get; init; }

    /// <summary>Incident reports not tied to a polling station: where it happened.</summary>
    public string? LocationDescription { get; init; }

    /// <summary>Form submissions only: which of the observer's submissions of the form at the polling station this is.</summary>
    public int? SubmissionNumber { get; init; }

    public int? SubmissionCount { get; init; }

    public BaseAnswerModel? Answer { get; init; }
    public NoteModel[] Notes { get; init; } = [];
    public SubmissionAttachmentModel[] Attachments { get; init; } = [];
}

/// <summary>A <see cref="QuestionResponseModel"/> as the queries read it (the answer as a one-item JSON array).</summary>
public record QuestionResponseRow
{
    public Guid SubmissionId { get; init; }
    public DateTime TimeSubmitted { get; init; }
    public Guid? MonitoringObserverId { get; init; }
    public string? ObserverName { get; init; }
    public string? Level1 { get; init; }
    public string? Level2 { get; init; }
    public string? Level3 { get; init; }
    public string? Level4 { get; init; }
    public string? Level5 { get; init; }
    public string? Number { get; init; }
    public string? LocationDescription { get; init; }
    public int? SubmissionNumber { get; init; }
    public int? SubmissionCount { get; init; }
    public BaseAnswerModel[]? Answers { get; init; }
    public NoteModel[]? Notes { get; init; }
    public SubmissionAttachmentModel[]? Attachments { get; init; }

    public QuestionResponseModel ToModel(SubmissionAttachmentModel[] presignedAttachments) => new()
    {
        SubmissionId = SubmissionId,
        TimeSubmitted = TimeSubmitted,
        MonitoringObserverId = MonitoringObserverId,
        ObserverName = ObserverName,
        Level1 = Level1,
        Level2 = Level2,
        Level3 = Level3,
        Level4 = Level4,
        Level5 = Level5,
        Number = Number,
        LocationDescription = LocationDescription,
        SubmissionNumber = SubmissionNumber,
        SubmissionCount = SubmissionCount,
        Answer = Answers?.FirstOrDefault(),
        Notes = Notes ?? [],
        Attachments = presignedAttachments
    };
}
