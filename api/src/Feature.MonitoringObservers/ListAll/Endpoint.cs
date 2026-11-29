using Authorization.Policies;
using Dapper;
using Vote.Monitor.Core.Models;
using Vote.Monitor.Domain.ConnectionFactory;
using Vote.Monitor.Domain.Specifications;

namespace Feature.MonitoringObservers.ListAll;

/// <summary>
/// Observers of every monitoring NGO in a round, for platform admins: the corrections list's observer filter, searched by
/// name, email or id. Platform admins see the name and email only where they correct polling stations, as there.
/// </summary>
public class Endpoint(INpgsqlConnectionFactory dbConnectionFactory)
    : Endpoint<Request, PagedResponse<RoundObserverModel>>
{
    public override void Configure()
    {
        Get("/api/election-rounds/{electionRoundId}/monitoring-observers:all");
        DontAutoTag();
        Options(x => x.WithTags("monitoring-observers"));
        Policies(PolicyNames.PlatformAdminsOnly);
        Summary(s =>
        {
            s.Summary = "Lists the observers of every monitoring NGO in an election round (platform admins)";
        });
    }

    public override async Task<PagedResponse<RoundObserverModel>> ExecuteAsync(Request req, CancellationToken ct)
    {
        const string source = """
                              FROM "MonitoringObservers" MO
                                  INNER JOIN "MonitoringNgos" MN ON MN."Id" = MO."MonitoringNgoId"
                                  INNER JOIN "Ngos" N ON N."Id" = MN."NgoId"
                                  INNER JOIN "Observers" O ON O."Id" = MO."ObserverId"
                                  INNER JOIN "AspNetUsers" U ON U."Id" = O."ApplicationUserId"
                              WHERE MO."ElectionRoundId" = @electionRoundId
                                AND (@searchText IS NULL
                                    OR U."DisplayName" ILIKE @searchText
                                    OR U."Email" ILIKE @searchText
                                    OR MO."Id"::text ILIKE @searchText
                                    OR O."Id"::text ILIKE @searchText)
                                AND (CARDINALITY(@monitoringObserverIds) = 0 OR MO."Id" = ANY(@monitoringObserverIds))
                                AND (CARDINALITY(@monitoringNgoIds) = 0 OR MN."Id" = ANY(@monitoringNgoIds))
                              """;

        var sql = $"""
                   SELECT COUNT(*)
                   {source};

                   SELECT MO."Id",
                          U."DisplayName",
                          U."Email",
                          MN."Id" AS "MonitoringNgoId",
                          N."Name" AS "NgoName"
                   {source}
                   ORDER BY U."DisplayName", MO."Id"
                   OFFSET @offset ROWS
                   FETCH NEXT @pageSize ROWS ONLY;
                   """;

        var args = new
        {
            electionRoundId = req.ElectionRoundId,
            searchText = string.IsNullOrWhiteSpace(req.SearchText) ? null : $"%{req.SearchText.Trim()}%",
            monitoringObserverIds = req.MonitoringObserverId?.Distinct().ToArray() ?? [],
            monitoringNgoIds = req.MonitoringNgoId?.Distinct().ToArray() ?? [],
            offset = PaginationHelper.CalculateSkip(req.PageSize, req.PageNumber),
            pageSize = req.PageSize
        };

        using var dbConnection = await dbConnectionFactory.GetOpenConnectionAsync(ct);
        using var multi = await dbConnection.QueryMultipleAsync(sql, args);

        var totalCount = multi.Read<int>().Single();
        var items = multi.Read<RoundObserverModel>().ToList();

        return new PagedResponse<RoundObserverModel>(items, totalCount, req.PageNumber, req.PageSize);
    }
}
