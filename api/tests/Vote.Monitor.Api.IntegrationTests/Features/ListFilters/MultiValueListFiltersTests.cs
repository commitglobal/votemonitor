using System.Net;
using System.Text.Json;
using Vote.Monitor.Api.IntegrationTests.Consts;
using Vote.Monitor.Api.IntegrationTests.Scenarios;
using Vote.Monitor.Core.Models;
using Vote.Monitor.Domain.Constants;

namespace Vote.Monitor.Api.IntegrationTests.Features.ListFilters;

using static ApiTesting;

/// <summary>List filters that take several values (a repeated query key) and keep rows matching any of them.</summary>
public class MultiValueListFiltersTests : BaseApiTestFixture
{
    [Test]
    public void PollingStationsList_ShouldKeepStationsMatchingAnyLevelValue()
    {
        var scenarioData = ScenarioBuilder.New(CreateClient)
            .WithElectionRound(ScenarioElectionRound.A, er => er
                .WithPollingStation(ScenarioPollingStation.Iasi, level1: "Iasi")
                .WithPollingStation(ScenarioPollingStation.Bacau, level1: "Bacau")
                .WithPollingStation(ScenarioPollingStation.Cluj, level1: "Cluj"))
            .Please();

        var url = $"/api/election-rounds/{scenarioData.ElectionRoundId}/polling-stations:list";

        Count(scenarioData.PlatformAdmin, url + "?level1Filter=Iasi").Should().Be(1);
        Count(scenarioData.PlatformAdmin, url + "?level1Filter=Iasi&level1Filter=Cluj").Should().Be(2);
        Count(scenarioData.PlatformAdmin, url).Should().Be(3);
    }

    [Test]
    public void PollingStationsList_ShouldMatchPartOfTheNumber()
    {
        var scenarioData = ScenarioBuilder.New(CreateClient)
            .WithElectionRound(ScenarioElectionRound.A, er => er
                .WithPollingStation(ScenarioPollingStation.Iasi, level1: "Iasi", number: "01/001")
                .WithPollingStation(ScenarioPollingStation.Bacau, level1: "Bacau", number: "01/002")
                .WithPollingStation(ScenarioPollingStation.Cluj, level1: "Cluj", number: "02/001"))
            .Please();

        var url = $"/api/election-rounds/{scenarioData.ElectionRoundId}/polling-stations:list";

        Count(scenarioData.PlatformAdmin, url + "?pollingStationNumberFilter=01%2F").Should().Be(2);
        Count(scenarioData.PlatformAdmin, url + "?pollingStationNumberFilter=001").Should().Be(2);
        Count(scenarioData.PlatformAdmin, url + "?pollingStationNumberFilter=02%2F001").Should().Be(1);
        Count(scenarioData.PlatformAdmin, url + "?pollingStationNumberFilter=001&level1Filter=Cluj").Should().Be(1);
    }

    [Test]
    public void LocationsList_ShouldKeepLocationsMatchingAnyLevelValue()
    {
        var scenarioData = ScenarioBuilder.New(CreateClient)
            .WithElectionRound(ScenarioElectionRound.A)
            .Please();

        var electionRoundId = scenarioData.ElectionRoundId;
        scenarioData.PlatformAdmin.PostWithResponse<JsonElement>($"/api/election-rounds/{electionRoundId}/locations",
            new
            {
                Locations = new[] { "Iasi", "Bacau", "Cluj" }.Select((level1, index) => new
                {
                    Level1 = level1, Level2 = "Center", DisplayOrder = index, Tags = new Dictionary<string, string>()
                })
            });

        var url = $"/api/election-rounds/{electionRoundId}/locations:list";

        Count(scenarioData.PlatformAdmin, url + "?level1Filter=Iasi").Should().Be(1);
        Count(scenarioData.PlatformAdmin, url + "?level1Filter=Iasi&level1Filter=Cluj").Should().Be(2);
        Count(scenarioData.PlatformAdmin, url).Should().Be(3);
    }

    [Test]
    public void MonitoringObserversList_ShouldKeepObserversMatchingAnyStatus()
    {
        var scenarioData = ScenarioBuilder.New(CreateClient)
            .WithObserver(ScenarioObserver.Alice)
            .WithObserver(ScenarioObserver.Bob)
            .WithNgo(ScenarioNgos.Alfa)
            .WithElectionRound(ScenarioElectionRound.A, er => er
                .WithMonitoringNgo(ScenarioNgos.Alfa, ngo => ngo
                    .WithMonitoringObserver(ScenarioObserver.Alice)
                    .WithMonitoringObserver(ScenarioObserver.Bob)))
            .Please();

        var admin = scenarioData.AdminOfNgo(ScenarioNgos.Alfa);
        var url = $"/api/election-rounds/{scenarioData.ElectionRoundId}/monitoring-observers";

        Count(admin, url).Should().Be(2);
        Count(admin, url + "?status=Active&status=Pending").Should().Be(2);
        Count(admin, url + "?status=Suspended").Should().Be(0);
    }

    [Test]
    public void PlatformLists_ShouldKeepRowsMatchingAnyValue()
    {
        var scenarioData = ScenarioBuilder.New(CreateClient)
            .WithObserver(ScenarioObserver.Alice)
            .WithNgo(ScenarioNgos.Alfa)
            .WithElectionRound(ScenarioElectionRound.A)
            .Please();

        var platformAdmin = scenarioData.PlatformAdmin;
        var ngoId = scenarioData.NgoIdByName(ScenarioNgos.Alfa);
        var unknownCountryId = Guid.NewGuid();

        Count(platformAdmin, "/api/observers?status=Active&status=Pending").Should().Be(1);
        Count(platformAdmin, "/api/observers?status=Deactivated").Should().Be(0);

        Count(platformAdmin, "/api/ngos?status=Activated&status=Deactivated").Should().Be(1);
        Count(platformAdmin, "/api/ngos?status=Deactivated").Should().Be(0);

        Count(platformAdmin, $"/api/ngos/{ngoId}/admins?status=Active&status=Pending").Should().Be(1);
        Count(platformAdmin, $"/api/ngos/{ngoId}/admins?status=Deactivated").Should().Be(0);
        Count(platformAdmin, $"/api/ngos/{ngoId}/staff?status=Active&status=Pending").Should().Be(0);

        Count(platformAdmin, "/api/election-rounds?electionRoundStatus=NotStarted&electionRoundStatus=Started")
            .Should().Be(1);
        Count(platformAdmin, "/api/election-rounds?electionRoundStatus=Archived").Should().Be(0);
        Count(platformAdmin, $"/api/election-rounds?countryId={CountriesList.RO.Id}&countryId={CountriesList.MD.Id}")
            .Should().Be(1);
        Count(platformAdmin, $"/api/election-rounds?countryId={CountriesList.MD.Id}").Should().Be(0);
        platformAdmin.GetAsync($"/api/election-rounds?countryId={CountriesList.RO.Id}&countryId={unknownCountryId}")
            .GetAwaiter().GetResult().StatusCode.Should().Be(HttpStatusCode.BadRequest);

        Count(platformAdmin, "/api/form-templates?formTemplateType=Opening&formTemplateType=Voting&formStatus=Drafted&formStatus=Published")
            .Should().Be(0);
    }

    [Test]
    public void PsiData_ShouldAcceptSeveralLevelAndNgoValues()
    {
        var scenarioData = ScenarioBuilder.New(CreateClient)
            .WithNgo(ScenarioNgos.Alfa)
            .WithElectionRound(ScenarioElectionRound.A, er => er.WithMonitoringNgo(ScenarioNgos.Alfa))
            .Please();

        var electionRoundId = scenarioData.ElectionRoundId;
        var monitoringNgoId = scenarioData.ElectionRound.MonitoringNgoIdByName(ScenarioNgos.Alfa);
        var query = $"?level1Filter=Iasi&level1Filter=Cluj&level2Filter=Center&monitoringNgoId={monitoringNgoId}&monitoringNgoId={Guid.NewGuid()}";

        Count(scenarioData.PlatformAdmin, $"/api/election-rounds/{electionRoundId}/information:all{query}")
            .Should().Be(0);
        scenarioData.PlatformAdmin.GetAsync($"/api/election-rounds/{electionRoundId}/information:export{query}")
            .GetAwaiter().GetResult().StatusCode.Should().Be(HttpStatusCode.OK);
    }

    /// <summary>Alice (Alfa) submitted a form in Iasi (01/001) and Cluj (02/001) and a quick report in Bacau (01/002).</summary>
    private ScenarioData RecordsScenario() =>
        ScenarioBuilder.New(CreateClient)
            .WithObserver(ScenarioObserver.Alice)
            .WithNgo(ScenarioNgos.Alfa)
            .WithElectionRound(ScenarioElectionRound.A, er => er
                .WithPollingStation(ScenarioPollingStation.Iasi, level1: "Iasi", number: "01/001")
                .WithPollingStation(ScenarioPollingStation.Bacau, level1: "Bacau", number: "01/002")
                .WithPollingStation(ScenarioPollingStation.Cluj, level1: "Cluj", number: "02/001")
                .WithMonitoringNgo(ScenarioNgos.Alfa, ngo => ngo
                    .WithMonitoringObserver(ScenarioObserver.Alice)
                    .WithForm("A", form => form
                        .WithSubmission(ScenarioObserver.Alice, ScenarioPollingStation.Iasi)
                        .WithSubmission(ScenarioObserver.Alice, ScenarioPollingStation.Cluj)))
                .WithQuickReport(ScenarioObserver.Alice, ScenarioPollingStation.Bacau))
            .Please();

    [Test]
    public void CorrectableRecords_ShouldKeepRecordsMatchingAnyLevelOrType()
    {
        var scenarioData = RecordsScenario();
        var url = $"/api/election-rounds/{scenarioData.ElectionRoundId}/polling-station-corrections:records";

        Count(scenarioData.PlatformAdmin, url).Should().Be(3);
        Count(scenarioData.PlatformAdmin, url + "?level1Filter=Iasi").Should().Be(1);
        Count(scenarioData.PlatformAdmin, url + "?level1Filter=Iasi&level1Filter=Bacau").Should().Be(2);
        Count(scenarioData.PlatformAdmin, url + "?level1Filter=Iasi&level1Filter=").Should().Be(1);

        Count(scenarioData.PlatformAdmin, url + "?recordType=FormSubmission").Should().Be(2);
        Count(scenarioData.PlatformAdmin, url + "?recordType=QuickReport").Should().Be(1);
        Count(scenarioData.PlatformAdmin, url + "?recordType=FormSubmission&recordType=QuickReport").Should().Be(3);
        Count(scenarioData.PlatformAdmin, url + "?recordType=IncidentReport").Should().Be(0);
        Count(scenarioData.PlatformAdmin, url + "?recordType=QuickReport&level1Filter=Iasi&level1Filter=Bacau")
            .Should().Be(1);
    }

    [Test]
    public void CorrectableRecords_ShouldMatchPartOfTheNumber()
    {
        var scenarioData = RecordsScenario();
        var url = $"/api/election-rounds/{scenarioData.ElectionRoundId}/polling-station-corrections:records";

        Count(scenarioData.PlatformAdmin, url + "?pollingStationNumberFilter=01%2F").Should().Be(2);
        Count(scenarioData.PlatformAdmin, url + "?pollingStationNumberFilter=001").Should().Be(2);
        Count(scenarioData.PlatformAdmin, url + "?pollingStationNumberFilter=02%2F001").Should().Be(1);
        Count(scenarioData.PlatformAdmin, url + "?pollingStationNumberFilter=001&level1Filter=Cluj").Should().Be(1);
    }

    [Test]
    public void AllFormSubmissions_ShouldKeepSubmissionsMatchingAnyLevelValue()
    {
        var scenarioData = RecordsScenario();
        var url = $"/api/election-rounds/{scenarioData.ElectionRoundId}/form-submissions:all";

        Count(scenarioData.PlatformAdmin, url).Should().Be(2);
        Count(scenarioData.PlatformAdmin, url + "?level1Filter=Iasi").Should().Be(1);
        Count(scenarioData.PlatformAdmin, url + "?level1Filter=Iasi&level1Filter=Cluj").Should().Be(2);
        Count(scenarioData.PlatformAdmin, url + "?level1Filter=Iasi&level1Filter=Bacau").Should().Be(1);
        Count(scenarioData.PlatformAdmin, url + "?level1Filter=Bacau").Should().Be(0);
        Count(scenarioData.PlatformAdmin, url + "?level1Filter=").Should().Be(2);
    }

    [Test]
    public void CorrectableRecords_ShouldMatchPartOfTheId()
    {
        var scenarioData = RecordsScenario();
        var url = $"/api/election-rounds/{scenarioData.ElectionRoundId}/polling-station-corrections:records";

        var ids = Ids(scenarioData.PlatformAdmin, url, "id");
        ids.Should().HaveCount(3);
        var id = ids[0];

        // Any part of the id, whatever its case.
        Ids(scenarioData.PlatformAdmin, url + $"?idFilter={id}", "id").Should().Equal(id);
        Ids(scenarioData.PlatformAdmin, url + $"?idFilter={id.Substring(9, 9).ToUpperInvariant()}", "id").Should().Contain(id);
        Count(scenarioData.PlatformAdmin, url + "?idFilter=not-an-id").Should().Be(0);
        Count(scenarioData.PlatformAdmin, url + "?idFilter=").Should().Be(3);
    }

    [Test]
    public void AllFormSubmissions_ShouldMatchPartOfTheId()
    {
        var scenarioData = RecordsScenario();
        var url = $"/api/election-rounds/{scenarioData.ElectionRoundId}/form-submissions:all";

        var ids = Ids(scenarioData.PlatformAdmin, url, "submissionId");
        ids.Should().HaveCount(2);
        var id = ids[0];

        Ids(scenarioData.PlatformAdmin, url + $"?idFilter={id}", "submissionId").Should().Equal(id);
        Ids(scenarioData.PlatformAdmin, url + $"?idFilter={id.Substring(9, 9).ToUpperInvariant()}", "submissionId").Should().Contain(id);
        Count(scenarioData.PlatformAdmin, url + "?idFilter=not-an-id").Should().Be(0);
    }

    [Test]
    public void CorrectableRecords_ShouldKeepRecordsOfAnyNgoOrObserver()
    {
        var scenarioData = TwoNgosScenario();
        var url = $"/api/election-rounds/{scenarioData.ElectionRoundId}/polling-station-corrections:records";
        var (alfa, beta) = MonitoringNgoIds(scenarioData);
        var (alice, bob) = Observers(scenarioData);

        Count(scenarioData.PlatformAdmin, url).Should().Be(3);
        Count(scenarioData.PlatformAdmin, url + $"?monitoringNgoId={alfa}").Should().Be(2);
        Count(scenarioData.PlatformAdmin, url + $"?monitoringNgoId={alfa}&monitoringNgoId={beta}").Should().Be(3);
        Count(scenarioData.PlatformAdmin, url + $"?monitoringObserverId={bob.MonitoringObserverId}").Should().Be(1);
        Count(scenarioData.PlatformAdmin, url + $"?monitoringObserverId={alice.MonitoringObserverId}&monitoringObserverId={bob.MonitoringObserverId}")
            .Should().Be(3);
        Count(scenarioData.PlatformAdmin, url + $"?monitoringObserverId={bob.MonitoringObserverId}&monitoringNgoId={alfa}").Should().Be(0);

        // Every row names its NGO and observer.
        Ids(scenarioData.PlatformAdmin, url + $"?monitoringObserverId={bob.MonitoringObserverId}", "monitoringObserverId")
            .Should().Equal(bob.MonitoringObserverId.ToString());
        Ids(scenarioData.PlatformAdmin, url + $"?monitoringObserverId={bob.MonitoringObserverId}", "monitoringNgoId")
            .Should().Equal(beta.ToString());
    }

    [Test]
    public void CorrectableRecords_ShouldSearchTheObserverEmail()
    {
        var scenarioData = TwoNgosScenario();
        var url = $"/api/election-rounds/{scenarioData.ElectionRoundId}/polling-station-corrections:records";
        var (_, bob) = Observers(scenarioData);

        Count(scenarioData.PlatformAdmin, url + $"?searchText={Uri.EscapeDataString(bob.Email.ToUpperInvariant())}").Should().Be(1);
    }

    [Test]
    public void RoundObservers_ShouldFindObserversOfEveryNgoByNameEmailOrId()
    {
        var scenarioData = TwoNgosScenario();
        var url = $"/api/election-rounds/{scenarioData.ElectionRoundId}/monitoring-observers:all";
        var (alfa, _) = MonitoringNgoIds(scenarioData);
        var (alice, bob) = Observers(scenarioData);

        Ids(scenarioData.PlatformAdmin, url, "id").Should()
            .BeEquivalentTo([alice.MonitoringObserverId.ToString(), bob.MonitoringObserverId.ToString()]);
        Ids(scenarioData.PlatformAdmin, url + $"?searchText={Uri.EscapeDataString(bob.Email)}", "id").Should()
            .Equal(bob.MonitoringObserverId.ToString());
        Ids(scenarioData.PlatformAdmin, url + $"?searchText={Uri.EscapeDataString(alice.DisplayName)}", "id").Should()
            .Equal(alice.MonitoringObserverId.ToString());
        Ids(scenarioData.PlatformAdmin, url + $"?searchText={bob.MonitoringObserverId.ToString()[..8].ToUpperInvariant()}", "id").Should()
            .Contain(bob.MonitoringObserverId.ToString());
        Ids(scenarioData.PlatformAdmin, url + $"?monitoringObserverId={bob.MonitoringObserverId}", "id").Should()
            .Equal(bob.MonitoringObserverId.ToString());
        Ids(scenarioData.PlatformAdmin, url + $"?monitoringNgoId={alfa}", "id").Should()
            .Equal(alice.MonitoringObserverId.ToString());
        Ids(scenarioData.PlatformAdmin, url + $"?monitoringNgoId={alfa}", "ngoName").Should()
            .ContainSingle().Which.Should().StartWith($"{ScenarioNgo.Alfa}-");

        scenarioData.AdminOfNgo(ScenarioNgos.Alfa).GetAsync(url).GetAwaiter().GetResult().StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
    }

    /// <summary>Alice (Alfa) sent a form from Iasi and a quick report from Bacau; Bob (Beta) a form from Cluj.</summary>
    private ScenarioData TwoNgosScenario() =>
        ScenarioBuilder.New(CreateClient)
            .WithObserver(ScenarioObserver.Alice)
            .WithObserver(ScenarioObserver.Bob)
            .WithNgo(ScenarioNgos.Alfa)
            .WithNgo(ScenarioNgos.Beta)
            .WithElectionRound(ScenarioElectionRound.A, er => er
                .WithPollingStation(ScenarioPollingStation.Iasi, level1: "Iasi", number: "01/001")
                .WithPollingStation(ScenarioPollingStation.Bacau, level1: "Bacau", number: "01/002")
                .WithPollingStation(ScenarioPollingStation.Cluj, level1: "Cluj", number: "02/001")
                .WithMonitoringNgo(ScenarioNgos.Alfa, ngo => ngo
                    .WithMonitoringObserver(ScenarioObserver.Alice)
                    .WithForm("A", form => form.WithSubmission(ScenarioObserver.Alice, ScenarioPollingStation.Iasi)))
                .WithMonitoringNgo(ScenarioNgos.Beta, ngo => ngo
                    .WithMonitoringObserver(ScenarioObserver.Bob)
                    .WithForm("B", form => form.WithSubmission(ScenarioObserver.Bob, ScenarioPollingStation.Cluj)))
                .WithQuickReport(ScenarioObserver.Alice, ScenarioPollingStation.Bacau))
            .Please();

    private static (Guid Alfa, Guid Beta) MonitoringNgoIds(ScenarioData scenarioData) =>
        (scenarioData.ElectionRound.MonitoringNgoIdByName(ScenarioNgos.Alfa),
            scenarioData.ElectionRound.MonitoringNgoIdByName(ScenarioNgos.Beta));

    private static ((Guid MonitoringObserverId, string DisplayName, string Email) Alice,
        (Guid MonitoringObserverId, string DisplayName, string Email) Bob) Observers(ScenarioData scenarioData)
    {
        var alice = scenarioData.ElectionRound.MonitoringNgoByName(ScenarioNgos.Alfa).ObserverByName(ScenarioObserver.Alice);
        var bob = scenarioData.ElectionRound.MonitoringNgoByName(ScenarioNgos.Beta).ObserverByName(ScenarioObserver.Bob);
        return ((alice.MonitoringObserverId, alice.DisplayName, alice.Email), (bob.MonitoringObserverId, bob.DisplayName, bob.Email));
    }

    private static List<string> Ids(HttpClient client, string url, string property) =>
        client.GetResponse<PagedResponse<JsonElement>>(url).Items.Select(x => x.GetProperty(property).GetString()!).ToList();

    private static int Count(HttpClient client, string url) =>
        client.GetResponse<PagedResponse<JsonElement>>(url).TotalCount;
}
