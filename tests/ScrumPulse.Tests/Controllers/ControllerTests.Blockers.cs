namespace ScrumPulse.Tests.Controllers;

using Microsoft.AspNetCore.Mvc;
using ScrumPulse.Api.Controllers;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using Xunit;

public partial class ControllerTests
{
    [Fact]
    public async Task BlockersController_CreateAndResolve_WorksAccurately()
    {
        var (dbContext, mediator, store, _) = CreateTestServices();
        var controller = new BlockersController(mediator, store);
        var memberId = Guid.NewGuid();

        var createRequest = new CreateBlockerRequest(
            Title: "Waiting for database credentials",
            Description: "Need staging connection string from DevOps",
            Category: BlockerCategory.EnvironmentAccess,
            SlaHoursLimit: 4,
            WorkItemId: null,
            RaisedById: memberId,
            SprintId: null,
            BlockedHours: 8.5
        );

        var createResult = await controller.Create(createRequest, "idemp-blocker-1");
        var blockerDto = ExtractValue(createResult);
        Assert.False(blockerDto.IsResolved);
        Assert.Equal(8.5, blockerDto.BlockedHours);

        var resolveRequest = new ResolveBlockerRequest("Credentials provided via Azure KeyVault", BlockedHours: 12.0);
        var resolveResult = await controller.Resolve(blockerDto.Id, resolveRequest);
        var resolvedDto = ExtractValue(resolveResult);
        Assert.True(resolvedDto.IsResolved);
        Assert.Equal(12.0, resolvedDto.BlockedHours);

        var resolvedBlocker = await dbContext.Blockers.FindAsync(blockerDto.Id);
        Assert.NotNull(resolvedBlocker);
        Assert.True(resolvedBlocker.IsResolved);
        Assert.Equal(12.0, resolvedBlocker.BlockedHours);
        Assert.Equal("Credentials provided via Azure KeyVault", resolvedBlocker.ResolutionNotes);
    }

    [Fact]
    public async Task BlockersController_Create_WithoutTitle_ReturnsBadRequest()
    {
        var (_, mediator, store, _) = CreateTestServices();
        var controller = new BlockersController(mediator, store);

        var request = new CreateBlockerRequest("", "Context", BlockerCategory.EnvironmentAccess, 4, null, Guid.NewGuid(), null);
        var result = await controller.Create(request, null);
        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.NotNull(badRequest.Value);
    }

    [Fact]
    public async Task BlockersController_Create_WithoutDescription_ReturnsBadRequest()
    {
        var (_, mediator, store, _) = CreateTestServices();
        var controller = new BlockersController(mediator, store);

        var request = new CreateBlockerRequest("Valid Title", "  ", BlockerCategory.EnvironmentAccess, 4, null, Guid.NewGuid(), null);
        var result = await controller.Create(request, null);
        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.NotNull(badRequest.Value);
    }

    [Fact]
    public async Task BlockersController_Resolve_WithoutNotes_ReturnsBadRequest()
    {
        var (_, mediator, store, _) = CreateTestServices();
        var controller = new BlockersController(mediator, store);

        var request = new ResolveBlockerRequest("  ");
        var result = await controller.Resolve(Guid.NewGuid(), request);
        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.NotNull(badRequest.Value);
    }

    [Fact]
    public async Task BlockersController_Update_WithBlockedHours_PersistsCorrectly()
    {
        var (dbContext, mediator, store, _) = CreateTestServices();
        var controller = new BlockersController(mediator, store);
        var memberId = Guid.NewGuid();

        var createRequest = new CreateBlockerRequest(
            Title: "Auth token timeout",
            Description: "Expired JWT tokens causing 401",
            Category: BlockerCategory.EnvironmentAccess,
            SlaHoursLimit: 4,
            WorkItemId: null,
            RaisedById: memberId,
            SprintId: null,
            BlockedHours: 2.5
        );

        var createResult = await controller.Create(createRequest, "idemp-update-1");
        var created = ExtractValue(createResult);
        Assert.Equal(2.5, created.BlockedHours);

        var updateRequest = new CreateBlockerRequest(
            Title: "Auth token timeout - Escalated to DevOps",
            Description: "Expired JWT tokens causing 401 - investigating auth server",
            Category: BlockerCategory.EnvironmentAccess,
            SlaHoursLimit: 8,
            WorkItemId: null,
            RaisedById: memberId,
            SprintId: null,
            BlockedHours: 7.0
        );

        var updateResult = await controller.Update(created.Id, updateRequest);
        var updated = ExtractValue(updateResult);
        Assert.Equal("Auth token timeout - Escalated to DevOps", updated.Title);
        Assert.Equal(7.0, updated.BlockedHours);

        var inDb = await dbContext.Blockers.FindAsync(created.Id);
        Assert.NotNull(inDb);
        Assert.Equal(7.0, inDb.BlockedHours);
    }

    [Fact]
    public async Task BlockersController_Resolve_WithNullBlockedHours_RetainsExistingBlockedHours()
    {
        var (dbContext, mediator, store, _) = CreateTestServices();
        var controller = new BlockersController(mediator, store);
        var memberId = Guid.NewGuid();

        var createRequest = new CreateBlockerRequest(
            Title: "Third-party webhook outage",
            Description: "Stripe test webhooks failing",
            Category: BlockerCategory.ThirdPartyApi,
            SlaHoursLimit: 12,
            WorkItemId: null,
            RaisedById: memberId,
            SprintId: null,
            BlockedHours: 11.5
        );

        var createResult = await controller.Create(createRequest, "idemp-webhook-1");
        var created = ExtractValue(createResult);
        Assert.Equal(11.5, created.BlockedHours);

        var resolveRequest = new ResolveBlockerRequest("Stripe restored service and webhooks resent", BlockedHours: null);
        var resolveResult = await controller.Resolve(created.Id, resolveRequest);
        var resolved = ExtractValue(resolveResult);

        Assert.True(resolved.IsResolved);
        Assert.Equal(11.5, resolved.BlockedHours); // Retained original 11.5h

        var inDb = await dbContext.Blockers.FindAsync(created.Id);
        Assert.NotNull(inDb);
        Assert.Equal(11.5, inDb.BlockedHours);
    }

    [Fact]
    public async Task BlockersController_GetAll_ReturnsBlockedHoursInDto()
    {
        var (dbContext, mediator, store, _) = CreateTestServices();
        var controller = new BlockersController(mediator, store);

        var firstBlocker = new Blocker
        {
            Id = Guid.NewGuid(),
            Title = "Blocker One",
            Description = "Context 1",
            BlockedHours = 5.5,
            RaisedAtUtc = DateTime.UtcNow
        };
        var secondBlocker = new Blocker
        {
            Id = Guid.NewGuid(),
            Title = "Blocker Two",
            Description = "Context 2",
            BlockedHours = 9.0,
            RaisedAtUtc = DateTime.UtcNow
        };
        dbContext.Blockers.AddRange(firstBlocker, secondBlocker);
        await dbContext.SaveChangesAsync();

        var getAllResult = await controller.GetAll(null, NoCancellation);
        var okResult = Assert.IsType<OkObjectResult>(getAllResult.Result);
        var list = Assert.IsAssignableFrom<IEnumerable<BlockerDto>>(okResult.Value).ToList();

        var dto1 = list.FirstOrDefault(blocker => blocker.Id == firstBlocker.Id);
        var dto2 = list.FirstOrDefault(blocker => blocker.Id == secondBlocker.Id);
        Assert.NotNull(dto1);
        Assert.Equal(5.5, dto1.BlockedHours);
        Assert.NotNull(dto2);
        Assert.Equal(9.0, dto2.BlockedHours);
    }
}
