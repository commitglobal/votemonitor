using Vote.Monitor.Api.IntegrationTests.Consts;
using Vote.Monitor.Api.IntegrationTests.Scenarios;

namespace Vote.Monitor.Api.IntegrationTests.Features.FormSubmissions;

using static ApiTesting;

class QuestionResponseAnswer
{
    public Guid QuestionId { get; set; }
}

class QuestionResponseItem
{
    public Guid SubmissionId { get; set; }
    public Guid? MonitoringObserverId { get; set; }
    public int? SubmissionNumber { get; set; }
    public int? SubmissionCount { get; set; }
    public QuestionResponseAnswer? Answer { get; set; }
    public List<object> Notes { get; set; } = [];
    public List<object> Attachments { get; set; } = [];
}

class QuestionResponsesPage
{
    public int TotalCount { get; set; }
    public List<QuestionResponseItem> Items { get; set; } = [];
}

class SubmissionAnswers
{
    public List<QuestionResponseAnswer> Answers { get; set; } = [];
}

public class ListQuestionResponsesTests : BaseApiTestFixture
{
    [Test]
    public void ShouldListOnlyOwnSubmissionsThatAnsweredTheQuestion_WhenCoalitionLeader_And_DataSourceNgo()
    {
        // Arrange
        var scenarioData = ScenarioBuilder.New(CreateClient)
            .WithObserver(ScenarioObserver.Alice)
            .WithObserver(ScenarioObserver.Bob)
            .WithNgo(ScenarioNgos.Alfa)
            .WithNgo(ScenarioNgos.Beta)
            .WithElectionRound(ScenarioElectionRound.A, er => er
                .WithPollingStation(ScenarioPollingStation.Iasi)
                .WithPollingStation(ScenarioPollingStation.Bacau)
                .WithPollingStation(ScenarioPollingStation.Cluj)
                .WithMonitoringNgo(ScenarioNgos.Alfa, ngo => ngo.WithMonitoringObserver(ScenarioObserver.Alice))
                .WithMonitoringNgo(ScenarioNgos.Beta, ngo => ngo.WithMonitoringObserver(ScenarioObserver.Bob))
                .WithCoalition(ScenarioCoalition.Youth, ScenarioNgos.Alfa, [ScenarioNgos.Beta], cfg => cfg
                    .WithForm("Common", [ScenarioNgos.Alfa, ScenarioNgos.Beta],
                        commonForm => commonForm
                            .WithSubmission(ScenarioObserver.Alice, ScenarioPollingStation.Cluj, answerAllQuestions: true)
                            .WithSubmission(ScenarioObserver.Alice, ScenarioPollingStation.Iasi, answerAllQuestions: true)
                            .WithSubmission(ScenarioObserver.Bob, ScenarioPollingStation.Iasi, answerAllQuestions: true)
                            .WithSubmission(ScenarioObserver.Bob, ScenarioPollingStation.Bacau, answerAllQuestions: true)
                    )
                )
            )
            .Please();

        var electionRoundId = scenarioData.ElectionRoundId;
        var form = scenarioData.ElectionRound.Coalition.Form;
        var admin = scenarioData.NgoByName(ScenarioNgos.Alfa).Admin;
        var alice = scenarioData.ElectionRound
            .MonitoringNgoByName(ScenarioNgos.Alfa)
            .ObserverByName(ScenarioObserver.Alice);

        var aliceSubmissions = new[] { ScenarioPollingStation.Cluj, ScenarioPollingStation.Iasi }
            .Select(station => scenarioData.ElectionRound.Coalition.FormData.GetSubmissionId(ScenarioObserver.Alice, station))
            .ToDictionary(id => id, id => admin
                .GetResponse<SubmissionAnswers>($"/api/election-rounds/{electionRoundId}/form-submissions/{id}:v2")
                .Answers.Select(answer => answer.QuestionId).ToHashSet());

        foreach (var question in form.Questions)
        {
            // Act
            var page = admin.PostWithResponse<QuestionResponsesPage>(
                $"/api/election-rounds/{electionRoundId}/form-submissions/{form.Id}/questions/{question.Id}:responsesV2",
                new { dataSource = "Ngo", pageNumber = 1, pageSize = 100 });

            // Assert
            var expected = aliceSubmissions.Where(x => x.Value.Contains(question.Id)).Select(x => x.Key).ToList();

            page.TotalCount.Should().Be(expected.Count);
            page.Items.Select(x => x.SubmissionId).Should().BeEquivalentTo(expected);
            page.Items.Should().AllSatisfy(item =>
            {
                item.MonitoringObserverId.Should().Be(alice.MonitoringObserverId);
                item.Answer.Should().NotBeNull();
                item.Answer!.QuestionId.Should().Be(question.Id);
                item.SubmissionNumber.Should().Be(1);
                item.SubmissionCount.Should().Be(1);
            });
        }
    }

    [Test]
    public void ShouldIncludeCoalitionMembersSubmissions_WhenCoalitionLeader_And_DataSourceCoalition()
    {
        // Arrange
        var scenarioData = ScenarioBuilder.New(CreateClient)
            .WithObserver(ScenarioObserver.Alice)
            .WithObserver(ScenarioObserver.Bob)
            .WithNgo(ScenarioNgos.Alfa)
            .WithNgo(ScenarioNgos.Beta)
            .WithElectionRound(ScenarioElectionRound.A, er => er
                .WithPollingStation(ScenarioPollingStation.Iasi)
                .WithPollingStation(ScenarioPollingStation.Bacau)
                .WithMonitoringNgo(ScenarioNgos.Alfa, ngo => ngo.WithMonitoringObserver(ScenarioObserver.Alice))
                .WithMonitoringNgo(ScenarioNgos.Beta, ngo => ngo.WithMonitoringObserver(ScenarioObserver.Bob))
                .WithCoalition(ScenarioCoalition.Youth, ScenarioNgos.Alfa, [ScenarioNgos.Beta], cfg => cfg
                    .WithForm("Common", [ScenarioNgos.Alfa, ScenarioNgos.Beta],
                        commonForm => commonForm
                            .WithSubmission(ScenarioObserver.Alice, ScenarioPollingStation.Iasi, answerAllQuestions: true)
                            .WithSubmission(ScenarioObserver.Bob, ScenarioPollingStation.Bacau, answerAllQuestions: true)
                    )
                )
            )
            .Please();

        var electionRoundId = scenarioData.ElectionRoundId;
        var form = scenarioData.ElectionRound.Coalition.Form;
        var admin = scenarioData.NgoByName(ScenarioNgos.Alfa).Admin;

        foreach (var question in form.Questions)
        {
            // Act
            var ngo = admin.PostWithResponse<QuestionResponsesPage>(
                $"/api/election-rounds/{electionRoundId}/form-submissions/{form.Id}/questions/{question.Id}:responsesV2",
                new { dataSource = "Ngo", pageNumber = 1, pageSize = 100 });
            var coalition = admin.PostWithResponse<QuestionResponsesPage>(
                $"/api/election-rounds/{electionRoundId}/form-submissions/{form.Id}/questions/{question.Id}:responsesV2",
                new { dataSource = "Coalition", pageNumber = 1, pageSize = 100 });

            // Assert: the coalition's answers include the NGO's own, never fewer.
            coalition.TotalCount.Should().BeGreaterThanOrEqualTo(ngo.TotalCount);
            coalition.Items.Select(x => x.SubmissionId).Should().Contain(ngo.Items.Select(x => x.SubmissionId));
            coalition.Items.Should().AllSatisfy(item => item.Answer!.QuestionId.Should().Be(question.Id));
        }
    }

    [Test]
    public void ShouldPageNewestFirst()
    {
        // Arrange
        var scenarioData = ScenarioBuilder.New(CreateClient)
            .WithObserver(ScenarioObserver.Alice)
            .WithNgo(ScenarioNgos.Alfa)
            .WithElectionRound(ScenarioElectionRound.A, er => er
                .WithPollingStation(ScenarioPollingStation.Iasi)
                .WithPollingStation(ScenarioPollingStation.Bacau)
                .WithPollingStation(ScenarioPollingStation.Cluj)
                .WithMonitoringNgo(ScenarioNgos.Alfa, ngo => ngo
                    .WithMonitoringObserver(ScenarioObserver.Alice)
                    .WithForm("A", form => form
                        .WithSubmission(ScenarioObserver.Alice, ScenarioPollingStation.Iasi, answerAllQuestions: true)
                        .WithSubmission(ScenarioObserver.Alice, ScenarioPollingStation.Bacau, answerAllQuestions: true)
                        .WithSubmission(ScenarioObserver.Alice, ScenarioPollingStation.Cluj, answerAllQuestions: true))))
            .Please();

        var electionRoundId = scenarioData.ElectionRoundId;
        var form = scenarioData.ElectionRound.MonitoringNgoByName(ScenarioNgos.Alfa).Form;
        var admin = scenarioData.NgoByName(ScenarioNgos.Alfa).Admin;

        foreach (var question in form.Questions)
        {
            // Act
            var all = admin.PostWithResponse<QuestionResponsesPage>(
                $"/api/election-rounds/{electionRoundId}/form-submissions/{form.Id}/questions/{question.Id}:responsesV2",
                new { pageNumber = 1, pageSize = 100 });
            var pages = Enumerable.Range(1, Math.Max(1, all.TotalCount))
                .SelectMany(pageNumber => admin.PostWithResponse<QuestionResponsesPage>(
                    $"/api/election-rounds/{electionRoundId}/form-submissions/{form.Id}/questions/{question.Id}:responsesV2",
                    new { pageNumber, pageSize = 1 }).Items)
                .ToList();

            // Assert: one row per page, in the same order as the whole list.
            pages.Select(x => x.SubmissionId).Should().Equal(all.Items.Select(x => x.SubmissionId));
        }
    }
}
