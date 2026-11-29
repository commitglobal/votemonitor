using Dapper;
using Module.Answers.Responses;
using Vote.Monitor.Core.RulesEngine;
using Vote.Monitor.Core.Services.FileStorage.Contracts;
using Vote.Monitor.Domain.ConnectionFactory;
using Vote.Monitor.Domain.Queries;
using Vote.Monitor.Domain.Specifications;

namespace Feature.IncidentReports.ListQuestionResponses;

/// <summary>
/// One question's answers across a form's incident reports (the same filter as <c>:aggregated-submissionsV2</c>), newest
/// first, each with its report, observer, place, and the notes and media left on the question.
/// </summary>
public class Endpoint(
    IAuthorizationService authorizationService,
    INpgsqlConnectionFactory dbConnectionFactory,
    IFileStorageService fileStorageService)
    : Endpoint<Request, Results<Ok<PagedResponse<QuestionResponseModel>>, NotFound>>
{
    public override void Configure()
    {
        Post("/api/election-rounds/{electionRoundId}/incident-reports/forms/{formId}/questions/{questionId}:responsesV2");
        DontAutoTag();
        Options(x => x.WithTags("incident-reports"));
        Policies(PolicyNames.NgoAdminOrStaff);
        Summary(s =>
        {
            s.Summary = "Lists one question's answers with their incident reports, notes and attachments (v2)";
            s.Description = "Only incident reports that answered the question; newest first";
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

        var filter = new FilterSqlCompiler(V2ReportFilterFields.IncidentReports).Build(req.Filter);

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
                   FROM "GetIncidentReportEntries"(@electionRoundId, @ngoId, @dataSource) s
                   WHERE {where};

                   SELECT s."Id" AS "SubmissionId",
                          s."TimeSubmitted",
                          s."MonitoringObserverId",
                          s."DisplayName" AS "ObserverName",
                          s."Level1",
                          s."Level2",
                          s."Level3",
                          s."Level4",
                          s."Level5",
                          s."Number",
                          s."LocationDescription",
                          {QuestionResponsesSql.Answers("s.\"Answers\"")} AS "Answers",
                          (SELECT COALESCE(JSONB_AGG(JSONB_BUILD_OBJECT(
                                  'QuestionId', N."QuestionId",
                                  'SubmissionId', s."Id",
                                  'Text', N."Text",
                                  'TimeSubmitted', COALESCE(N."LastModifiedOn", N."CreatedOn"),
                                  'MonitoringObserverId', s."MonitoringObserverId") ORDER BY N."CreatedOn"), '[]'::JSONB)
                           FROM "IncidentReportNotes" N
                           WHERE N."IncidentReportId" = s."Id"
                             AND N."QuestionId" = @questionId) AS "Notes",
                          (SELECT COALESCE(JSONB_AGG(JSONB_BUILD_OBJECT(
                                  'SubmissionId', s."Id",
                                  'QuestionId', A."QuestionId",
                                  'FilePath', A."FilePath",
                                  'UploadedFileName', A."UploadedFileName",
                                  'FileName', A."FileName",
                                  'MimeType', A."MimeType",
                                  'TimeSubmitted', A."CreatedOn") ORDER BY A."CreatedOn"), '[]'::JSONB)
                           FROM "IncidentReportAttachments" A
                           WHERE A."IncidentReportId" = s."Id"
                             AND A."QuestionId" = @questionId
                             AND A."IsDeleted" = FALSE
                             AND A."IsCompleted" = TRUE) AS "Attachments"
                   FROM "GetIncidentReportEntries"(@electionRoundId, @ngoId, @dataSource) s
                   WHERE {where}
                   ORDER BY {QuestionResponsesSql.OrderBy("s.\"Id\"")}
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
