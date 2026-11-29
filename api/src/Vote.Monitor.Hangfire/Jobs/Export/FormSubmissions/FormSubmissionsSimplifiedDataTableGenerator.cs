using Vote.Monitor.Hangfire.Jobs.Export.FormSubmissions.ReadModels;

namespace Vote.Monitor.Hangfire.Jobs.Export.FormSubmissions;

public class FormSubmissionsSimplifiedDataTableGenerator
{
    private readonly List<string> _header;
    private readonly List<List<object>> _dataTable;
    private readonly Guid _formId;

    private readonly Dictionary<Guid, SimplifiedAnswerWriter> _answerWriters;
    private readonly List<SubmissionModel> _submissions = [];

    private FormSubmissionsSimplifiedDataTableGenerator(List<string> header,
        List<List<object>> dataTable,
        Guid formId,
        List<SimplifiedAnswerWriter> answerWriters)
    {
        _header = header;
        _dataTable = dataTable;
        _formId = formId;
        _answerWriters = answerWriters.ToDictionary(x => x.QuestionId);
    }

    internal static FormSubmissionsSimplifiedDataTableGenerator For(List<string> header,
        List<List<object>> dataTable,
        Guid formId,
        List<SimplifiedAnswerWriter> answerWriters)
    {
        return new FormSubmissionsSimplifiedDataTableGenerator(header, dataTable, formId, answerWriters);
    }

    public FormSubmissionsSimplifiedDataTableGenerator ForSubmission(SubmissionModel submission)
    {
        if (submission.FormId != _formId)
        {
            // ignore submission if it is not for the current form
            return this;
        }

        MapToAnswerData(submission);

        var row = new List<object>
        {
           submission.SubmissionId.ToString(),
           submission.SubmissionNumber,
           submission.TimeSubmitted.ToString("s"),
           submission.FollowUpStatusName ?? submission.FollowUpStatus.Value,
           string.Join("; ", submission.Labels ?? []),
           submission.IsCompleted,
           submission.Level1,
           submission.Level2,
           submission.Level3,
           submission.Level4,
           submission.Level5,
           submission.Number,
           submission.NgoName,
           submission.MonitoringObserverId.ToString(),
           submission.DisplayName,
           submission.Email,
           submission.PhoneNumber,
           string.Join(", ", submission.Tags ?? []),
        };

        _dataTable.Add(row);
        return this;
    }

    public FormSubmissionsSimplifiedDataTableGenerator ForSubmissions(List<SubmissionModel> submissions)
    {
        foreach (var submission in submissions)
        {
            ForSubmission(submission);
        }

        return this;
    }

    private void MapToAnswerData(SubmissionModel submission)
    {
        _submissions.Add(submission);
        var answerNotes = submission
            .Notes
            .GroupBy(x => x.QuestionId)
            .ToDictionary(x => x.Key, y => y.ToList());

        var answerAttachments = submission
            .Attachments
            .GroupBy(x => x.QuestionId)
            .ToDictionary(x => x.Key, y => y.ToList());

        foreach (var answer in submission.Answers)
        {
            var notes = answerNotes.GetValueOrDefault(answer.QuestionId, []);
            var attachments = answerAttachments.GetValueOrDefault(answer.QuestionId, []);
            if (_answerWriters.TryGetValue(answer.QuestionId, out var writer))
            {
                writer.WithSubmission(submission.SubmissionId, answer, attachments, notes);
            }
        }
    }

    public (List<string> header, List<List<object>> dataTable) Please()
    {
        foreach (var writer in _answerWriters.Values)
        {
            _header.AddRange(writer.Header);
        }

        _header.Add(CommentsFormatter.ColumnHeader);

        for (var index = 0; index < _submissions.Count; index++)
        {
            var submission = _submissions[index];
            foreach (var writer in _answerWriters.Values)
            {
                _dataTable[index].AddRange(writer.Write(submission.SubmissionId));
            }

            _dataTable[index].Add(CommentsFormatter.Format(submission.Comments));
        }

        return (_header, _dataTable);
    }

}
