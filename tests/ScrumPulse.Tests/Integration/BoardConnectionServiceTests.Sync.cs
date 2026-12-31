namespace ScrumPulse.Tests.Integration;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Integration;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using Xunit;

public partial class BoardConnectionServiceTests
{
    [Fact]
    public async Task Sync_ThrowsInvalidOperation_WhenNoBoardIsConnected()
    {
        await using var context = CreateContext();

        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateService(context).SyncAsync());
    }

    [Fact]
    public async Task Sync_ImportsNothingAndSaysWhy_WhenTheConnectionIsTurnedOff()
    {
        await using var context = CreateContext();
        var service = CreateService(context);
        await service.SaveConnectionAsync(SaveRequest(isEnabled: false));

        var result = await service.SyncAsync();

        Assert.Equal(0, result.ImportedCount);
        Assert.Contains(result.Warnings, warning => warning.Contains("turned off", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Sync_ImportsNothingAndSaysWhy_WhenNoCredentialIsStored()
    {
        await using var context = CreateContext();
        var service = CreateService(context);
        await service.SaveConnectionAsync(SaveRequest(personalAccessToken: null));

        var result = await service.SyncAsync();

        Assert.Equal(0, result.ImportedCount);
        Assert.Contains(result.Warnings, warning => warning.Contains("access token", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Sync_SaysTheRosterHasNoEmailAddresses_RatherThanReportingACleanZero()
    {
        await SeedRosterAsync(new TeamMember { Name = "Priya Raman", Email = string.Empty });

        await using var context = CreateContext();
        var service = CreateService(context);
        await service.SaveConnectionAsync(SaveRequest(assigneeFilter: BoardAssigneeFilter.RosterMembersOnly));

        var result = await service.SyncAsync();

        Assert.Equal(0, result.ImportedCount);
        Assert.Contains(result.Warnings, warning => warning.Contains("email address", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Sync_RecordsAGenericStatus_WhenTheBoardFails()
    {
        await SeedRosterAsync(new TeamMember { Name = "Priya Raman", Email = "priya.raman@contoso.com" });

        var syncClient = new FakeBoardSyncClient
        {
            FetchFailure = new HttpRequestException(
                "TF400813: The user 'svc-contoso@fabrikam.onmicrosoft.com' is not authorised to access https://dev.azure.com/contoso-internal.")
        };

        await using var context = CreateContext();
        var service = CreateService(context, syncClient);
        await service.SaveConnectionAsync(SaveRequest());

        var result = await service.SyncAsync();

        Assert.Equal(0, result.ImportedCount);

        await using var verification = CreateContext();
        var status = (await verification.BoardConnections.SingleAsync()).LastSyncStatus;

        Assert.NotNull(status);
        Assert.DoesNotContain("TF400813", status, StringComparison.Ordinal);
        Assert.DoesNotContain("contoso-internal", status, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onmicrosoft.com", status, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Sync_UpsertsItemsAndSeparatesCreatedFromUpdated()
    {
        await SeedRosterAsync(new TeamMember { Name = "Priya Raman", Email = "priya.raman@contoso.com" });

        var syncClient = new FakeBoardSyncClient { Items = [Imported("4182"), Imported("4183")] };

        await using (var first = CreateContext())
        {
            var service = CreateService(first, syncClient);
            await service.SaveConnectionAsync(SaveRequest());

            var initial = await service.SyncAsync();

            Assert.Equal(2, initial.ImportedCount);
            Assert.Equal(2, initial.CreatedCount);
        }

        syncClient.Items = [Imported("4182"), Imported("4183"), Imported("4184")];

        await using var second = CreateContext();
        var repeat = await CreateService(second, syncClient).SyncAsync();

        Assert.Equal(3, repeat.ImportedCount);
        Assert.Equal(1, repeat.CreatedCount);

        await using var verification = CreateContext();
        Assert.Equal(3, await verification.WorkItems.CountAsync());
    }

    [Fact]
    public async Task Sync_RecordsWhenItRanAndHowMuchItBrought()
    {
        await SeedRosterAsync(new TeamMember { Name = "Priya Raman", Email = "priya.raman@contoso.com" });

        var syncClient = new FakeBoardSyncClient { Items = [Imported("4182"), Imported("4183")] };

        await using var context = CreateContext();
        var service = CreateService(context, syncClient);
        await service.SaveConnectionAsync(SaveRequest());
        await service.SyncAsync();

        await using var verification = CreateContext();
        var connection = await verification.BoardConnections.SingleAsync();

        Assert.Equal(FixedNow, connection.LastSyncedAtUtc);
        Assert.Equal(2, connection.LastSyncItemCount);
        Assert.Contains("2", connection.LastSyncStatus!, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Priya Raman")]
    [InlineData("priya.raman@contoso.com")]
    [InlineData("priya raman")]
    public async Task Sync_MatchesAnAssigneeByEveryNameABoardMightReport(string assignedToDisplayName)
    {
        // Matches by name, email, and the part before the @.
        var member = new TeamMember { Name = "Priya Raman", Email = "priya.raman@contoso.com" };
        await SeedRosterAsync(member);

        var syncClient = new FakeBoardSyncClient
        {
            Items = [Imported("4182", assignedToDisplayName: assignedToDisplayName)]
        };

        await using var context = CreateContext();
        var service = CreateService(context, syncClient);
        await service.SaveConnectionAsync(SaveRequest());

        var result = await service.SyncAsync();

        Assert.Empty(result.UnmatchedAssignees);

        await using var verification = CreateContext();
        Assert.Equal(member.Id, (await verification.WorkItems.SingleAsync()).AssigneeId);
    }

    [Fact]
    public async Task Sync_ImportsAnUnmatchedAssigneesItemUnattributedAndNamesThePerson()
    {
        await SeedRosterAsync(new TeamMember { Name = "Priya Raman", Email = "priya.raman@contoso.com" });

        var syncClient = new FakeBoardSyncClient
        {
            Items = [Imported("4182", assignedToDisplayName: "Client Developer")]
        };

        await using var context = CreateContext();
        var service = CreateService(context, syncClient);
        await service.SaveConnectionAsync(SaveRequest());

        var result = await service.SyncAsync();

        Assert.Equal(1, result.ImportedCount);
        Assert.Contains("Client Developer", result.UnmatchedAssignees);

        await using var verification = CreateContext();
        Assert.Null((await verification.WorkItems.SingleAsync()).AssigneeId);
    }

    [Fact]
    public async Task Sync_MatchesAnIterationPathToASprintByItsLeaf()
    {
        // Only the last part of the path is the name of the sprint.
        await SeedRosterAsync(new TeamMember { Name = "Priya Raman", Email = "priya.raman@contoso.com" });

        Guid sprintId;

        await using (var seeding = CreateContext())
        {
            var sprint = new Sprint
            {
                Name = "Sprint 12",
                StartDate = FixedNow.AddDays(-7),
                EndDate = FixedNow.AddDays(7)
            };

            seeding.Sprints.Add(sprint);
            await seeding.SaveChangesAsync();
            sprintId = sprint.Id;
        }

        var syncClient = new FakeBoardSyncClient
        {
            Items = [Imported("4182", iterationPath: @"Contoso\Sprint 12")]
        };

        await using var context = CreateContext();
        var service = CreateService(context, syncClient);
        await service.SaveConnectionAsync(SaveRequest());
        await service.SyncAsync();

        await using var verification = CreateContext();
        Assert.Equal(sprintId, (await verification.WorkItems.SingleAsync()).SprintId);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task Sync_CreatesTheSprintsOfTheBoard(bool hasActiveSprint, bool expectedActive)
    {
        await SeedRosterAsync(new TeamMember { Name = "Priya Raman", Email = "priya.raman@contoso.com" });

        await using (var seeding = CreateContext())
        {
            seeding.Sprints.Add(new Sprint { Name = "Ours", IsActive = hasActiveSprint });
            await seeding.SaveChangesAsync();
        }

        static ImportedWorkItem InSprint(string id, string path, int startsInDays) => Imported(id, iterationPath: path) with
        {
            IterationStart = FixedNow.Date.AddDays(startsInDays),
            IterationEnd = FixedNow.Date.AddDays(startsInDays + 11)
        };

        var syncClient = new FakeBoardSyncClient
        {
            Items = [InSprint("1", @"Contoso\Sprint 11", -20), InSprint("2", @"Contoso\Sprint 12", -6), InSprint("3", @"Contoso\Sprint 12", -6), Imported("4", iterationPath: "Contoso")]
        };

        await using var context = CreateContext();
        var service = CreateService(context, syncClient);
        await service.SaveConnectionAsync(SaveRequest());
        await service.SyncAsync();

        await using var verification = CreateContext();
        var sprints = await verification.Sprints.Where(sprint => sprint.Name != "Ours").OrderBy(sprint => sprint.Name).ToListAsync();
        Assert.Equal([("Sprint 11", false), ("Sprint 12", expectedActive)], sprints.Select(sprint => (sprint.Name, sprint.IsActive)));
        Assert.Equal(1, await verification.WorkItems.CountAsync(item => item.SprintId == null));
    }

    [Fact]
    public async Task Sync_ReportsUnmappedStates_WhenItemsContainUnknownBoardColumns()
    {
        await SeedRosterAsync(new TeamMember { Name = "Priya Raman", Email = "priya.raman@contoso.com" });

        var syncClient = new FakeBoardSyncClient
        {
            Items = [Imported("7001", status: WorkItemStatus.Backlog, boardState: "In Security Review")]
        };

        await using var context = CreateContext();
        var service = CreateService(context, syncClient);
        await service.SaveConnectionAsync(SaveRequest());

        var result = await service.SyncAsync();

        Assert.Equal(1, result.ImportedCount);
        Assert.Contains("In Security Review", result.UnmappedStates);
    }

    [Fact]
    public async Task UnknownBoardColumns_AreNamedFromEitherRoute()
    {
        await using var context = CreateContext();
        var fromFile = await CreateService(context).ImportFromFileAsync("ID,Title,State,Iteration Path\n1,A,Waiting for vendor,\\\n");
        Assert.Contains("Waiting for vendor", fromFile.UnmappedStates);

        await CreateService(context).SaveConnectionAsync(SaveRequest(assigneeFilter: BoardAssigneeFilter.EveryoneInAreaPath));
        var item = new ImportedWorkItem
        {
            ExternalId = "2",
            Key = "AB#2",
            Title = "AB#2",
            Timeline = new StageTimeline { UnmappedStates = ["Parked"] }
        };
        var synced = await CreateService(context, new FakeBoardSyncClient { Items = [item] }).SyncAsync();
        Assert.Contains("Parked", synced.UnmappedStates);
    }
}
