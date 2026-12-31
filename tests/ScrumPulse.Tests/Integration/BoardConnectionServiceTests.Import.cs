namespace ScrumPulse.Tests.Integration;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using Xunit;

public partial class BoardConnectionServiceTests
{
    [Fact]
    public async Task ImportFromFile_CreatesACredentiallessConnection_WhenNoneExists()
    {
        await using var context = CreateContext();

        var result = await CreateService(context).ImportFromFileAsync(
            "ID,Title,State\n4182,Totals,Active\n");

        Assert.Equal(1, result.ImportedCount);

        await using var verification = CreateContext();
        var connection = await verification.BoardConnections.SingleAsync();

        Assert.False(connection.HasStoredCredential);
        Assert.Equal(WorkItemOrigin.FileImport, connection.Provider);
    }

    [Fact]
    public async Task ImportFromFile_UnderRosterMembersOnly_DropsOutsidersKeepsUnassignedAndSaysHowMany()
    {
        await SeedRosterAsync(new TeamMember { Name = "Priya Raman", Email = "priya.raman@contoso.com" });

        await using var context = CreateContext();
        var service = CreateService(context);
        await service.SaveConnectionAsync(SaveRequest(assigneeFilter: BoardAssigneeFilter.RosterMembersOnly));

        var result = await service.ImportFromFileAsync(
            """
            ID,Title,State,Assigned To
            4182,Ours,Active,Priya Raman <priya.raman@contoso.com>
            4183,Theirs,Active,Client Developer <dev@client.example>
            4184,Unclaimed,Active,
            """);

        Assert.Equal(2, result.ImportedCount);
        Assert.Contains(result.Warnings, warning => warning.Contains("outside this squad", StringComparison.OrdinalIgnoreCase));

        await using var verification = CreateContext();
        var externalIds = await verification.WorkItems.Select(item => item.ExternalId).ToListAsync();

        Assert.Contains("4182", externalIds);
        Assert.Contains("4184", externalIds);
        Assert.DoesNotContain("4183", externalIds);
    }

    [Fact]
    public async Task ImportFromFile_UpdatesExistingItems_WithoutDuplicating_WhenSameExternalIdImportedAgain()
    {
        await using var context = CreateContext();
        var service = CreateService(context);
        await service.SaveConnectionAsync(SaveRequest(contentPolicy: ContentSensitivityPolicy.RedactedTitles));

        var firstResult = await service.ImportFromFileAsync(
            """
            ID,Title,State,Story Points
            5001,Initial Feature,Active,3
            """);

        Assert.Equal(1, firstResult.ImportedCount);
        Assert.Equal(1, firstResult.CreatedCount);

        var secondResult = await service.ImportFromFileAsync(
            """
            ID,Title,State,Story Points
            5001,Updated Feature Name,Closed,5
            5002,Brand New Task,Active,2
            """);

        Assert.Equal(2, secondResult.ImportedCount);
        Assert.Equal(1, secondResult.CreatedCount); // Only 5002 is new; 5001 was updated

        await using var verification = CreateContext();
        var allItems = await verification.WorkItems.OrderBy(workItem => workItem.ExternalId).ToListAsync();
        Assert.Equal(2, allItems.Count);

        var updated = allItems.First(workItem => workItem.ExternalId == "5001");
        Assert.Equal("Updated Feature Name", updated.Title);
        Assert.Equal(WorkItemStatus.Done, updated.Status);
        Assert.Equal(5, updated.StoryPoints);
    }

    [Fact]
    public async Task ImportFromFile_ParsesVariedCsvColumns_StoryPointsAndIterationPath()
    {
        await using var context = CreateContext();
        var service = CreateService(context);
        await service.SaveConnectionAsync(SaveRequest(contentPolicy: ContentSensitivityPolicy.RedactedTitles));

        var result = await service.ImportFromFileAsync(
            """
            ID,Work Item Type,Title,State,Story Points,Priority,Iteration Path,Tags
            6001,User Story,"Export Reports to PDF",Closed,"8",1,Contoso\Sprint 1,Reporting
            """);

        Assert.Equal(1, result.ImportedCount);
        Assert.Equal(1, result.CreatedCount);

        await using var verification = CreateContext();
        var item = await verification.WorkItems.SingleAsync(workItem => workItem.ExternalId == "6001");
        Assert.Equal("Export Reports to PDF", item.Title);
        Assert.Equal(WorkItemStatus.Done, item.Status);
        Assert.Equal(8, item.StoryPoints);
    }

    [Fact]
    public async Task ImportFromFile_ExplainsWhenNothingCouldBeImported()
    {
        await using var context = CreateContext();
        var service = CreateService(context);

        Assert.NotEmpty((await service.ImportFromFileAsync("ID,Title\n")).Warnings);
        var result = await service.ImportFromFileAsync("ID,State,Assigned To\n1,Active,Somebody Else\n");
        Assert.Equal(0, result.ImportedCount);
        Assert.Contains(result.Warnings, warning => warning.Contains("outside this squad", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ImportFromFile_LeavesItemsCreatedByHandAlone()
    {
        await using var context = CreateContext();
        context.WorkItems.Add(new WorkItem { Title = "Mine", ExternalId = "1", Origin = WorkItemOrigin.Manual });
        await context.SaveChangesAsync();

        var result = await CreateService(context).ImportFromFileAsync("ID,Title,State\n1,Theirs,Active\n");

        Assert.Contains(result.Warnings, warning => warning.Contains("created here by hand", StringComparison.Ordinal));
        Assert.Equal("Mine", Assert.Single(context.WorkItems).Title);
    }
}
