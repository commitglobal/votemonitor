using Module.Answers.Responses;
using Vote.Monitor.Core.Models;
using Vote.Monitor.Core.RulesEngine;
using Vote.Monitor.Core.Services.FileStorage.Contracts;
using Vote.Monitor.Domain.Queries;
using Vote.Monitor.Domain.Specifications;

namespace Feature.Form.Submissions.ListQuestionResponses;

/// <summary>
/// One question's answers across a form's submissions (the same filter as <c>:aggregatedV2</c>), newest first, each with
/// its submission, observer, polling station, and the notes and media left on the question.
/// </summary>
public class Endpoint(
    IAuthorizationService authorizationService,
    INpgsqlConnectionFactory dbConnectionFactory,
    IFileStorageService fileStorageService)
    : Endpoint<Request, Results<Ok<PagedResponse<QuestionResponseModel>>, NotFound>>
{
    public override void Configure()
    {
        Post("/api/election-rounds/{electionRoundId}/form-submissions/{formId}/questions/{questionId}:responsesV2");
        DontAutoTag();
        Options(x => x.WithTags("form-submissions"));
        Policies(PolicyNames.NgoAdminOrStaff);
        Summary(s =>
        {
            s.Summary = "Lists one question's answers with their submissions, notes and attachments (v2)";
            s.Description = "Only submissions that answered the question; newest first";
        });
    }

    public override async Task<Results<Ok<PagedResponse<QuestionResponseModel>>, NotFound>> ExecuteAsync(Request req,
        CancellationToken ct)
    {
        var authorizationResult =
            await authorizationService.AuthorizeAsync(User, new MonitoringNgoAdminOrStaffRequirement(req.ElectionRoundId));
        if (!authorizationResult.Succeeded)
        {
            return TypedResults.NotFound();
        }

        var filter = new FilterSqlCompiler(SubmissionFilterFields.All).Build(req.Filter);

        var parameters = new DynamicParameters();
        parameters.Add("electionRoundId", req.ElectionRoundId);
        parameters.Add("ngoId", req.NgoId);
        parameters.Add("dataSource", req.DataSource.ToString());
        parameters.Add("formId", req.FormId);
        parameters.Add("questionId", req.QuestionId);
        parameters.Add("offset", PaginationHelper.CalculateSkip(req.PageSize, req.PageNumber));
        parameters.Add("pageSize", req.PageSize);
        filter.AddTo(parameters);

        var where = $"""
                     s."FormId" = @formId
                       AND {QuestionResponsesSql.Answered("s.\"Answers\"")}
                       AND ({filter.Sql})
                     """;

        var sql = $"""
                   SELECT COUNT(1)
                   FROM "GetFormSubmissionEntries"(@electionRoundId, @ngoId, @dataSource) s
                   WHERE {where};

                   SELECT s."SubmissionId",
                          s."TimeSubmitted",
                          s."MonitoringObserverId",
                          s."DisplayName" AS "ObserverName",
                          s."Level1",
                          s."Level2",
                          s."Level3",
                          s."Level4",
                          s."Level5",
                          s."Number",
                          s."SubmissionNumber",
                          s."SubmissionCount",
                          {QuestionResponsesSql.Answers("s.\"Answers\"")} AS "Answers",
                          (SELECT COALESCE(JSONB_AGG(JSONB_BUILD_OBJECT(
                                  'QuestionId', N -> 'QuestionId',
                                  'SubmissionId', s."SubmissionId",
                                  'Text', N -> 'Text',
                                  'TimeSubmitted', N -> 'TimeSubmitted',
                                  'MonitoringObserverId', s."MonitoringObserverId") ORDER BY N ->> 'TimeSubmitted'), '[]'::JSONB)
                           FROM JSONB_ARRAY_ELEMENTS(COALESCE(s."Notes", '[]'::JSONB)) N
                           WHERE N ->> 'QuestionId' = @questionId::TEXT) AS "Notes",
                          (SELECT COALESCE(JSONB_AGG(JSONB_BUILD_OBJECT(
                                  'SubmissionId', s."SubmissionId",
                                  'QuestionId', F -> 'QuestionId',
                                  'FilePath', F -> 'FilePath',
                                  'UploadedFileName', F -> 'UploadedFileName',
                                  'FileName', F -> 'FileName',
                                  'MimeType', F -> 'MimeType',
                                  'TimeSubmitted', F -> 'TimeSubmitted') ORDER BY F ->> 'TimeSubmitted'), '[]'::JSONB)
                           FROM JSONB_ARRAY_ELEMENTS(COALESCE(s."Attachments", '[]'::JSONB)) F
                           WHERE F ->> 'QuestionId' = @questionId::TEXT) AS "Attachments"
                   FROM "GetFormSubmissionEntries"(@electionRoundId, @ngoId, @dataSource) s
                   WHERE {where}
                   ORDER BY {QuestionResponsesSql.OrderBy("s.\"SubmissionId\"")}
                   LIMIT @pageSize OFFSET @offset
                   """;

        int totalCount;
        List<QuestionResponseRow> rows;
        using (var dbConnection = await dbConnectionFactory.GetOpenConnectionAsync(ct))
        {
            using var multi = await dbConnection.QueryMultipleAsync(new CommandDefinition(sql, parameters, cancellationToken: ct));
            totalCount = await multi.ReadSingleAsync<int>();
            rows = (await multi.ReadAsync<QuestionResponseRow>()).ToList();
        }

        var items = await Task.WhenAll(rows.Select(async row =>
            row.ToModel(await fileStorageService.PresignAsync(row.Attachments ?? []))));

        return TypedResults.Ok(new PagedResponse<QuestionResponseModel>(items.ToList(), totalCount, req.PageNumber, req.PageSize));
    }
}
