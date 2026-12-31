namespace ScrumPulse.Tests.Controllers;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Api.Controllers;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Persistence;
using Xunit;

public class RetrospectivesControllerTests
{
    private static readonly CancellationToken NoCancellation = CancellationToken.None;

    private AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"ScrumPulse_RetroTests_{Guid.NewGuid()}")
            .Options;
        return new AppDbContext(options);
    }

    private T ExtractValue<T>(ActionResult<T> result) where T : class
    {
        if (result.Value != null) return result.Value;
        if (result.Result is OkObjectResult okResult && okResult.Value is T value) return value;
        throw new InvalidOperationException($"Could not extract {typeof(T).Name}");
    }

    [Fact]
    public async Task CreateActionItem_ReturnsDto_WithCorrectFields()
    {
        var dbContext = CreateDb();
        var assignee = new TeamMember { Id = Guid.NewGuid(), Name = "Alice Dev" };
        dbContext.TeamMembers.Add(assignee);
        await dbContext.SaveChangesAsync(NoCancellation);

        var controller = new RetrospectivesController(dbContext);
        var request = new CreateRetroActionItemRequest(
            SprintId: null,
            Title: "Automate regression suite",
            AssigneeId: assignee.Id,
            DueDate: DateTime.UtcNow.AddDays(7)
        );

        var result = await controller.CreateActionItem(request, NoCancellation);
        var action = ExtractValue(result);

        Assert.NotEqual(Guid.Empty, action.Id);
        Assert.Equal("Automate regression suite", action.Title);
        Assert.Equal(assignee.Id, action.AssigneeId);
        Assert.Equal("Alice Dev", action.AssigneeName);
        Assert.False(action.IsCompleted);
    }

    [Fact]
    public async Task ToggleActionItem_ReturnsFullDto_NotAnonymousObject()
    {
        var dbContext = CreateDb();
        var assignee = new TeamMember { Id = Guid.NewGuid(), Name = "Bob QA" };
        dbContext.TeamMembers.Add(assignee);
        var actionItem = new RetroActionItem
        {
            Title = "Setup Playwright scaffold",
            AssigneeId = assignee.Id,
            IsCompleted = false,
            DueDate = DateTime.UtcNow.AddDays(7)
        };
        dbContext.RetroActionItems.Add(actionItem);
        await dbContext.SaveChangesAsync(NoCancellation);

        var controller = new RetrospectivesController(dbContext);

        var result = await controller.ToggleActionItem(actionItem.Id, NoCancellation);
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var action = Assert.IsType<RetroActionItemDto>(okResult.Value);

        Assert.Equal(actionItem.Id, action.Id);
        Assert.Equal("Setup Playwright scaffold", action.Title);
        Assert.Equal(assignee.Id, action.AssigneeId);
        Assert.Equal("Bob QA", action.AssigneeName);
        Assert.True(action.IsCompleted);
        Assert.NotNull(action.DueDate);
    }

    [Fact]
    public async Task ToggleActionItem_TogglesBackToFalse()
    {
        var dbContext = CreateDb();
        var actionItem = new RetroActionItem
        {
            Title = "Refactor CI config",
            IsCompleted = true
        };
        dbContext.RetroActionItems.Add(actionItem);
        await dbContext.SaveChangesAsync(NoCancellation);

        var controller = new RetrospectivesController(dbContext);

        var result = await controller.ToggleActionItem(actionItem.Id, NoCancellation);
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var action = Assert.IsType<RetroActionItemDto>(okResult.Value);

        Assert.False(action.IsCompleted);
        Assert.Equal("Refactor CI config", action.Title);
    }

    [Fact]
    public async Task ToggleActionItem_ReturnsNotFound_ForMissingId()
    {
        var dbContext = CreateDb();
        var controller = new RetrospectivesController(dbContext);

        var result = await controller.ToggleActionItem(Guid.NewGuid(), NoCancellation);
        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task UpdateActionItem_ReturnsUpdatedDto()
    {
        var dbContext = CreateDb();
        var assignee = new TeamMember { Id = Guid.NewGuid(), Name = "Carol" };
        dbContext.TeamMembers.Add(assignee);
        var actionItem = new RetroActionItem
        {
            Title = "Original",
            AssigneeId = assignee.Id,
            IsCompleted = false
        };
        dbContext.RetroActionItems.Add(actionItem);
        await dbContext.SaveChangesAsync(NoCancellation);

        var controller = new RetrospectivesController(dbContext);

        var updateRequest = new UpdateRetroActionItemRequest(
            SprintId: null,
            Title: "Updated action",
            AssigneeId: assignee.Id,
            DueDate: DateTime.UtcNow.AddDays(14),
            IsCompleted: true
        );

        var result = await controller.UpdateActionItem(actionItem.Id, updateRequest, NoCancellation);
        var action = ExtractValue(result);

        Assert.Equal("Updated action", action.Title);
        Assert.True(action.IsCompleted);
        Assert.Equal("Carol", action.AssigneeName);
    }

    [Fact]
    public async Task UpdateActionItem_ReturnsNotFound_ForMissingId()
    {
        var dbContext = CreateDb();
        var controller = new RetrospectivesController(dbContext);

        var request = new UpdateRetroActionItemRequest(null, "Test", null, null, false);
        var result = await controller.UpdateActionItem(Guid.NewGuid(), request, NoCancellation);
        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task DeleteActionItem_ReturnsNoContent()
    {
        var dbContext = CreateDb();
        var actionItem = new RetroActionItem { Title = "To delete" };
        dbContext.RetroActionItems.Add(actionItem);
        await dbContext.SaveChangesAsync(NoCancellation);

        var controller = new RetrospectivesController(dbContext);
        var result = await controller.DeleteActionItem(actionItem.Id, NoCancellation);
        Assert.IsType<NoContentResult>(result);

        var remaining = await dbContext.RetroActionItems.CountAsync(NoCancellation);
        Assert.Equal(0, remaining);
    }

    [Fact]
    public async Task DeleteActionItem_ReturnsNotFound_ForMissingId()
    {
        var dbContext = CreateDb();
        var controller = new RetrospectivesController(dbContext);
        var result = await controller.DeleteActionItem(Guid.NewGuid(), NoCancellation);
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task CreateCard_ReturnsAnonymousAuthorName_WhenIsAnonymous()
    {
        var dbContext = CreateDb();
        var controller = new RetrospectivesController(dbContext);

        var request = new CreateRetroCardRequest(
            SprintId: null,
            Category: RetroCategory.Ideas,
            Content: "Try Playwright for E2E tests",
            AuthorId: null,
            IsAnonymous: true
        );

        var result = await controller.CreateCard(request, NoCancellation);
        var card = ExtractValue(result);

        Assert.Equal("Anonymous", card.AuthorName);
        Assert.True(card.IsAnonymous);
        Assert.Equal(1, card.UpvotesCount); // default initial vote
    }

    [Fact]
    public async Task VoteCard_IncrementsUpvotesCount()
    {
        var dbContext = CreateDb();
        var controller = new RetrospectivesController(dbContext);

        var createReq = new CreateRetroCardRequest(null, RetroCategory.WentWell, "Great sprint", null, false);
        var created = ExtractValue(await controller.CreateCard(createReq, NoCancellation));
        Assert.Equal(1, created.UpvotesCount);

        var voteResult = await controller.VoteCard(created.Id, NoCancellation);
        var voteOk = Assert.IsType<OkObjectResult>(voteResult);
        var voted = Assert.IsType<RetroCardDto>(voteOk.Value);
        Assert.Equal(2, voted.UpvotesCount);
    }

    [Fact]
    public async Task VoteCard_ReturnsNotFound_ForMissingId()
    {
        var dbContext = CreateDb();
        var controller = new RetrospectivesController(dbContext);
        var result = await controller.VoteCard(Guid.NewGuid(), NoCancellation);
        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task GetCards_ReturnsFilteredBySprint()
    {
        var dbContext = CreateDb();
        var sprint1 = Guid.NewGuid();
        var sprint2 = Guid.NewGuid();
        dbContext.RetroCards.AddRange(
            new RetroCard { SprintId = sprint1, Category = RetroCategory.WentWell, Content = "Card 1", UpvotesCount = 1 },
            new RetroCard { SprintId = sprint2, Category = RetroCategory.Ideas, Content = "Card 2", UpvotesCount = 1 }
        );
        await dbContext.SaveChangesAsync(NoCancellation);

        var controller = new RetrospectivesController(dbContext);

        var allResult = await controller.GetCards(null, NoCancellation);
        var allDtos = ExtractValue(allResult);
        Assert.Equal(2, allDtos.Count());

        var filteredResult = await controller.GetCards(sprint1, NoCancellation);
        var filteredDtos = ExtractValue(filteredResult);
        Assert.Single(filteredDtos);
        Assert.Equal("Card 1", filteredDtos.First().Content);
    }

    [Fact]
    public async Task GetActionItems_ReturnsFilteredBySprint()
    {
        var dbContext = CreateDb();
        var sprint1 = Guid.NewGuid();
        var sprint2 = Guid.NewGuid();
        dbContext.RetroActionItems.AddRange(
            new RetroActionItem { SprintId = sprint1, Title = "Action 1" },
            new RetroActionItem { SprintId = sprint2, Title = "Action 2" }
        );
        await dbContext.SaveChangesAsync(NoCancellation);

        var controller = new RetrospectivesController(dbContext);

        var allResult = await controller.GetActionItems(null, NoCancellation);
        var allDtos = ExtractValue(allResult);
        Assert.Equal(2, allDtos.Count());

        var filteredResult = await controller.GetActionItems(sprint1, NoCancellation);
        var filteredDtos = ExtractValue(filteredResult);
        Assert.Single(filteredDtos);
        Assert.Equal("Action 1", filteredDtos.First().Title);
    }

    [Fact]
    public async Task UpdateCard_ReturnsNotFound_ForMissingId()
    {
        var dbContext = CreateDb();
        var controller = new RetrospectivesController(dbContext);
        var request = new UpdateRetroCardRequest(null, RetroCategory.WentWell, "Test", null, false);
        var result = await controller.UpdateCard(Guid.NewGuid(), request, NoCancellation);
        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task DeleteCard_ReturnsNoContent_AndRemovesFromDb()
    {
        var dbContext = CreateDb();
        var card = new RetroCard { Category = RetroCategory.Ideas, Content = "To delete", UpvotesCount = 1 };
        dbContext.RetroCards.Add(card);
        await dbContext.SaveChangesAsync(NoCancellation);

        var controller = new RetrospectivesController(dbContext);
        var result = await controller.DeleteCard(card.Id, NoCancellation);
        Assert.IsType<NoContentResult>(result);
        Assert.Equal(0, await dbContext.RetroCards.CountAsync(NoCancellation));
    }

    [Fact]
    public async Task DeleteCard_ReturnsNotFound_ForMissingId()
    {
        var dbContext = CreateDb();
        var controller = new RetrospectivesController(dbContext);
        var result = await controller.DeleteCard(Guid.NewGuid(), NoCancellation);
        Assert.IsType<NotFoundResult>(result);
    }
}
