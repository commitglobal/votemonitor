using System.Text.Json;
using System.Text.Json.Nodes;
using Vote.Monitor.Core.RulesEngine;
using Vote.Monitor.Core.RulesEngine.Rules;
using Vote.Monitor.Domain.Queries;

namespace Vote.Monitor.Domain.UnitTests.Queries;

/// <summary>
/// The caller NGO's review work as V2 filter fields of every report list: review stage, review status, reviewers,
/// severity and labels. The web app's simple filters and its advanced query builder (`where`) both send them.
/// </summary>
public class V2ReportFilterReviewFieldsTests
{
    public static TheoryData<string> Reports => new() { "FormSubmissions", "IncidentReports", "CitizenReports", "QuickReports" };

    private static IReadOnlyDictionary<string, FilterField> FieldsOf(string report) => report switch
    {
        "FormSubmissions" => V2ReportFilterFields.FormSubmissions,
        "IncidentReports" => V2ReportFilterFields.IncidentReports,
        "CitizenReports" => V2ReportFilterFields.CitizenReports,
        "QuickReports" => V2ReportFilterFields.QuickReports,
        _ => throw new ArgumentOutOfRangeException(nameof(report))
    };

    private static FilterRule Rule(object rule) => JsonSerializer.Deserialize<FilterRule>(JsonSerializer.Serialize(rule))!;

    private static CompiledFilter Compile(string report, object rule) =>
        new FilterSqlCompiler(FieldsOf(report), parameterPrefixer: FilterSqlCompiler.FunctionParameter).Build(Rule(rule));

    private static JsonObject ParametersOf(CompiledFilter filter) => JsonNode.Parse(filter.ToJsonParameters())!.AsObject();

    [Theory]
    [MemberData(nameof(Reports))]
    public void EveryReport_ShouldOfferTheReviewFields(string report)
    {
        FieldsOf(report).Keys.Should().Contain(["stageId", "reviewStatus", "reviewerId", "hasReviewer", "severity", "labels"]);
    }

    [Theory]
    [MemberData(nameof(Reports))]
    public void StageId_In_ShouldMatchTheStageAndItsSubStages(string report)
    {
        var stageId = Guid.NewGuid();

        var filter = Compile(report, new { op = "in", field = "stageId", values = new[] { stageId } });

        // The record's stage and the stage it is a sub-stage of, so a parent stage matches its whole branch.
        filter.Sql.Should().Contain("s.\"StageId\"").And.Contain("\"ParentStageId\"");
        ParametersOf(filter).ToJsonString().Should().Contain(stageId.ToString());
    }

    [Theory]
    [MemberData(nameof(Reports))]
    public void StageId_ShouldRejectANonGuid(string report)
    {
        var act = () => Compile(report, new { op = "in", field = "stageId", values = new[] { "not-a-stage" } });

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [MemberData(nameof(Reports))]
    public void ReviewStatus_In_ShouldFilterOnTheStatus(string report)
    {
        var filter = Compile(report, new { op = "in", field = "reviewStatus", values = new[] { "InReview", "Reviewed" } });

        filter.Sql.Should().Contain("s.\"ReviewStatus\"");
        var parameters = ParametersOf(filter).ToJsonString();
        parameters.Should().Contain("InReview").And.Contain("Reviewed");
    }

    [Theory]
    [MemberData(nameof(Reports))]
    public void ReviewStatus_ShouldRejectAnUnknownStatus(string report)
    {
        var act = () => Compile(report, new { op = "eq", field = "reviewStatus", value = "Approved" });

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [MemberData(nameof(Reports))]
    public void ReviewerId_InAndNotIn_ShouldFilterOnTheReviewers(string report)
    {
        var reviewerId = Guid.NewGuid();

        var anyOf = Compile(report, new { op = "in", field = "reviewerId", values = new[] { reviewerId } });
        var noneOf = Compile(report, new { op = "notIn", field = "reviewerId", values = new[] { reviewerId } });

        anyOf.Sql.Should().Contain("s.\"ReviewerIds\"");
        noneOf.Sql.Should().Contain("s.\"ReviewerIds\"").And.NotBe(anyOf.Sql);
        ParametersOf(anyOf).ToJsonString().Should().Contain(reviewerId.ToString());
    }

    [Theory]
    [MemberData(nameof(Reports))]
    public void ReviewerId_ShouldOnlyTakeAnyOfOrNoneOf(string report)
    {
        var act = () => Compile(report, new { op = "eq", field = "reviewerId", value = Guid.NewGuid() });

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [MemberData(nameof(Reports))]
    public void HasReviewer_False_ShouldMatchRecordsNobodyReviews(string report)
    {
        var filter = Compile(report, new { op = "eq", field = "hasReviewer", value = false });

        filter.Sql.Should().Contain("cardinality(s.\"ReviewerIds\") > 0");
        ParametersOf(filter)["filter_0"]!.GetValue<bool>().Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(Reports))]
    public void Severity_In_ShouldFilterOnTheSeverity(string report)
    {
        var filter = Compile(report, new { op = "in", field = "severity", values = new[] { "High", "Urgent" } });

        filter.Sql.Should().Contain("s.\"Severity\"");
        ParametersOf(filter).ToJsonString().Should().Contain("High").And.Contain("Urgent");
    }

    [Theory]
    [MemberData(nameof(Reports))]
    public void Severity_ShouldRejectAnUnknownLevel(string report)
    {
        var act = () => Compile(report, new { op = "eq", field = "severity", value = "Critical" });

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [MemberData(nameof(Reports))]
    public void Labels_In_ShouldMatchIgnoringCase(string report)
    {
        var filter = Compile(report, new { op = "in", field = "labels", values = new[] { "  Fraud " } });

        ParametersOf(filter).ToJsonString().Should().Contain("fraud").And.NotContain("Fraud");
    }

    [Theory]
    [MemberData(nameof(Reports))]
    public void Labels_IsEmpty_ShouldTakeNoValue(string report)
    {
        var filter = Compile(report, new { op = "isEmpty", field = "labels" });

        filter.Sql.Should().NotBe("1 = 1");
        ParametersOf(filter).Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(Reports))]
    public void AdvancedQuery_ShouldCombineReviewFieldsInNestedGroups(string report)
    {
        // As the advanced query builder sends it: stage AND (severity OR NOT a reviewer).
        var stageId = Guid.NewGuid();
        var reviewerId = Guid.NewGuid();
        var query = new
        {
            op = "and",
            values = new object[]
            {
                new { op = "in", field = "stageId", values = new[] { stageId } },
                new
                {
                    op = "or",
                    values = new object[]
                    {
                        new { op = "in", field = "severity", values = new[] { "Urgent" } },
                        new { op = "not", values = new object[] { new { op = "in", field = "reviewerId", values = new[] { reviewerId } } } },
                    }
                },
            }
        };

        var filter = Compile(report, query);

        filter.Sql.Should().Contain("\"ParentStageId\"").And.Contain("s.\"Severity\"").And.Contain("s.\"ReviewerIds\"");
        filter.Sql.Should().Contain(" AND ").And.Contain(" OR ").And.Contain("NOT");
        var parameters = ParametersOf(filter).ToJsonString();
        parameters.Should().Contain(stageId.ToString()).And.Contain("Urgent").And.Contain(reviewerId.ToString());
    }
}
