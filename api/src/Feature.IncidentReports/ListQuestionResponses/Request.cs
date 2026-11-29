using Vote.Monitor.Core.Models;
using Vote.Monitor.Core.Security;

namespace Feature.IncidentReports.ListQuestionResponses;

public class Request : BaseFilterConditionsSortPaginatedRequest
{
    public Guid ElectionRoundId { get; set; }

    [FromClaim(ApplicationClaimTypes.NgoId)]
    public Guid NgoId { get; set; }

    public Guid FormId { get; set; }

    public Guid QuestionId { get; set; }

    public DataSource DataSource { get; set; } = DataSource.Ngo;
}
