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
    public async Task WorkItemsController_CRUD_AndStageTransitions_Succeed()
    {
        var (dbContext, mediator, store, _) = CreateTestServices();
        var controller = new WorkItemsController(mediator, store, dbContext);

        var createRequest = new CreateWorkItemRequest(
            Title: "Build OAuth Flow",
            Description: "Implement PKCE auth for SPA\n\n**Acceptance Criteria (DoR):**\n- User can authenticate with OAuth 2.0 PKCE",
            Type: WorkItemType.UserStory,
            Priority: PriorityLevel.High,
            StoryPoints: 5,
            AssigneeId: null,
            SprintId: null,
            PrNumber: null,
            PrUrl: null,
            PrBranch: null,
            TargetBranch: "main"
        );

        var createResult = await controller.Create(createRequest, "idemp-key-1", NoCancellation);
        var createdDto = ExtractValue(createResult);
        Assert.Equal("Build OAuth Flow", createdDto.Title);

        var advanceRequest = new AdvanceStageRequest(WorkItemStatus.InProgress);
        var advanceResult = await controller.AdvanceStage(createdDto.Id, advanceRequest, NoCancellation);
        var updatedDto = ExtractValue(advanceResult);
        Assert.Equal(WorkItemStatus.InProgress, updatedDto.Status);

        var gatesRequest = new UpdateQualityGatesRequest(
            DorAcceptanceCriteria: true,
            DorDependencies: true,
            DorWireframe: true,
            DodUnitTests: true,
            DodPeerReview: true,
            DodMergedToMaster: true,
            DodStagingVerified: true
        );
        var gatesResult = await controller.UpdateQualityGates(createdDto.Id, gatesRequest, NoCancellation);
        var gatesDto = ExtractValue(gatesResult);
        Assert.True(gatesDto.DodUnitTestsPassed);

        var getAllResult = await controller.GetAll(cancellationToken: NoCancellation);
        var allOk = Assert.IsType<OkObjectResult>(getAllResult.Result);
        var allItems = Assert.IsAssignableFrom<IEnumerable<WorkItemDto>>(allOk.Value);
        Assert.Single(allItems);

        var zeroPointRequest = new CreateWorkItemRequest(
            Title: "Backend refactor with hours",
            Description: "Team uses hour estimation",
            Type: WorkItemType.TaskPbi,
            Priority: PriorityLevel.Medium,
            StoryPoints: 0,
            AssigneeId: null,
            SprintId: null,
            PrNumber: null,
            PrUrl: null,
            PrBranch: null,
            TargetBranch: "main",
            EstimatedHours: 15.0
        );
        var zeroPointResult = await controller.Create(zeroPointRequest, "idemp-key-zero-pts", NoCancellation);
        var zeroPointDto = ExtractValue(zeroPointResult);
        Assert.Equal(0, zeroPointDto.StoryPoints);
        Assert.Equal(15.0, zeroPointDto.EstimatedHours);
    }

    [Fact]
    public async Task WorkItemsController_CreateUserStory_WithoutAcceptanceCriteria_ReturnsBadRequestWithMandatoryMessage()
    {
        var (dbContext, mediator, store, _) = CreateTestServices();
        var controller = new WorkItemsController(mediator, store, dbContext);

        var request = new CreateWorkItemRequest(
            Title: "Invalid User Story without AC",
            Description: "Some general description without criteria",
            Type: WorkItemType.UserStory,
            Priority: PriorityLevel.Medium,
            StoryPoints: 3,
            AssigneeId: null,
            SprintId: null,
            PrNumber: null,
            PrUrl: null,
            PrBranch: null,
            TargetBranch: "main"
        );

        var result = await controller.Create(request, null, NoCancellation);

        var badRequestResult = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.NotNull(badRequestResult.Value);

        var json = System.Text.Json.JsonSerializer.Serialize(badRequestResult.Value);
        Assert.Contains("Acceptance criteria is mandatory to add user story", json);
    }

    [Fact]
    public async Task WorkItemsController_CreateUserStory_WithAcceptanceCriteria_Succeeds()
    {
        var (dbContext, mediator, store, _) = CreateTestServices();
        var controller = new WorkItemsController(mediator, store, dbContext);

        var request = new CreateWorkItemRequest(
            Title: "Valid User Story with AC",
            Description: "User login feature\n\n**Acceptance Criteria (DoR):**\n- User receives JWT upon valid credentials\n- Error shown on invalid password",
            Type: WorkItemType.UserStory,
            Priority: PriorityLevel.High,
            StoryPoints: 5,
            AssigneeId: null,
            SprintId: null,
            PrNumber: null,
            PrUrl: null,
            PrBranch: null,
            TargetBranch: "main"
        );

        var result = await controller.Create(request, null, NoCancellation);
        var created = ExtractValue(result);

        Assert.NotNull(created);
        Assert.Equal("Valid User Story with AC", created.Title);
        Assert.Equal(WorkItemType.UserStory, created.Type);
    }

    [Fact]
    public async Task WorkItemsController_CreateTaskOrBug_WithoutAcceptanceCriteria_Succeeds()
    {
        var (dbContext, mediator, store, _) = CreateTestServices();
        var controller = new WorkItemsController(mediator, store, dbContext);

        // Bug does not require acceptance criteria
        var bugRequest = new CreateWorkItemRequest(
            Title: "Fix memory leak in websocket handler",
            Description: "Websocket connections are not disposed properly",
            Type: WorkItemType.Bug,
            Priority: PriorityLevel.Critical,
            StoryPoints: 2,
            AssigneeId: null,
            SprintId: null,
            PrNumber: null,
            PrUrl: null,
            PrBranch: null,
            TargetBranch: "main"
        );

        var bugResult = await controller.Create(bugRequest, null, NoCancellation);
        var bugDto = ExtractValue(bugResult);
        Assert.Equal(WorkItemType.Bug, bugDto.Type);

        // TechTask / TaskPbi does not require acceptance criteria
        var taskRequest = new CreateWorkItemRequest(
            Title: "Upgrade EF Core to v10",
            Description: "Upgrade NuGet packages",
            Type: WorkItemType.TaskPbi,
            Priority: PriorityLevel.Low,
            StoryPoints: 1,
            AssigneeId: null,
            SprintId: null,
            PrNumber: null,
            PrUrl: null,
            PrBranch: null,
            TargetBranch: "main"
        );

        var taskResult = await controller.Create(taskRequest, null, NoCancellation);
        var taskDto = ExtractValue(taskResult);
        Assert.Equal(WorkItemType.TaskPbi, taskDto.Type);
    }

    [Fact]
    public async Task WorkItemsController_UpdateUserStory_Succeeds()
    {
        var (dbContext, mediator, store, _) = CreateTestServices();
        var controller = new WorkItemsController(mediator, store, dbContext);

        var createRequest = new CreateWorkItemRequest(
            Title: "Initial Story",
            Description: "Initial description\n\n**Acceptance Criteria (DoR):**\n- Initial criteria",
            Type: WorkItemType.UserStory,
            Priority: PriorityLevel.Medium,
            StoryPoints: 3,
            AssigneeId: null,
            SprintId: null,
            PrNumber: null,
            PrUrl: null,
            PrBranch: null,
            TargetBranch: "main"
        );

        var createResult = await controller.Create(createRequest, null, NoCancellation);
        var created = ExtractValue(createResult);

        var updateRequest = new UpdateWorkItemRequest(
            Title: "Updated Story by Developer",
            Description: "Updated description\n\n**Acceptance Criteria (DoR):**\n- Updated criteria",
            Type: WorkItemType.UserStory,
            Priority: PriorityLevel.High,
            StoryPoints: 5,
            AssigneeId: null,
            SprintId: null,
            PrNumber: "PR-456",
            PrUrl: "https://github.com/org/repo/pull/456",
            PrBranch: "feature/auth",
            TargetBranch: "main"
        );

        var updateResult = await controller.Update(created.Id, updateRequest, NoCancellation);
        var updateOk = Assert.IsType<OkObjectResult>(updateResult.Result);
        var updatedDto = Assert.IsType<WorkItemDto>(updateOk.Value);

        Assert.Equal("Updated Story by Developer", updatedDto.Title);
        Assert.Equal(5, updatedDto.StoryPoints);
    }

    [Fact]
    public async Task WorkItemsController_Create_WithoutTitle_ReturnsBadRequest()
    {
        var (dbContext, mediator, store, _) = CreateTestServices();
        var controller = new WorkItemsController(mediator, store, dbContext);

        var request = new CreateWorkItemRequest(
            Title: "",
            Description: "Some desc\n\n**Acceptance Criteria (DoR):**\n- Valid AC",
            Type: WorkItemType.UserStory,
            Priority: PriorityLevel.Medium,
            StoryPoints: 3,
            AssigneeId: null,
            SprintId: null,
            PrNumber: null,
            PrUrl: null,
            PrBranch: null,
            TargetBranch: "main"
        );

        var result = await controller.Create(request, null, NoCancellation);
        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.NotNull(badRequest.Value);
    }

    [Fact]
    public async Task WorkItemsController_Create_UserStoryWithoutAcceptanceCriteria_ReturnsBadRequest()
    {
        var (dbContext, mediator, store, _) = CreateTestServices();
        var controller = new WorkItemsController(mediator, store, dbContext);

        var request = new CreateWorkItemRequest(
            Title: "Story without AC",
            Description: "Just some description without acceptance criteria marker",
            Type: WorkItemType.UserStory,
            Priority: PriorityLevel.Medium,
            StoryPoints: 3,
            AssigneeId: null,
            SprintId: null,
            PrNumber: null,
            PrUrl: null,
            PrBranch: null,
            TargetBranch: "main"
        );

        var result = await controller.Create(request, null, NoCancellation);
        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.NotNull(badRequest.Value);
    }

    [Fact]
    public async Task WorkItemsController_Update_WithoutTitle_ReturnsBadRequest()
    {
        var (dbContext, mediator, store, _) = CreateTestServices();
        var controller = new WorkItemsController(mediator, store, dbContext);

        var createRequest = new CreateWorkItemRequest(
            Title: "Initial Story",
            Description: "Initial description\n\n**Acceptance Criteria (DoR):**\n- Initial criteria",
            Type: WorkItemType.UserStory,
            Priority: PriorityLevel.Medium,
            StoryPoints: 3,
            AssigneeId: null,
            SprintId: null,
            PrNumber: null,
            PrUrl: null,
            PrBranch: null,
            TargetBranch: "main"
        );

        var createResult = await controller.Create(createRequest, null, NoCancellation);
        var created = ExtractValue(createResult);

        var updateRequest = new UpdateWorkItemRequest(
            Title: "   ",
            Description: "Updated description\n\n**Acceptance Criteria (DoR):**\n- Updated criteria",
            Type: WorkItemType.UserStory,
            Priority: PriorityLevel.High,
            StoryPoints: 5,
            AssigneeId: null,
            SprintId: null,
            PrNumber: null,
            PrUrl: null,
            PrBranch: null,
            TargetBranch: "main"
        );

        var updateResult = await controller.Update(created.Id, updateRequest, NoCancellation);
        var badRequest = Assert.IsType<BadRequestObjectResult>(updateResult.Result);
        Assert.NotNull(badRequest.Value);
    }

    [Fact]
    public async Task WorkItemsController_Update_UserStoryWithoutAcceptanceCriteria_ReturnsBadRequest()
    {
        var (dbContext, mediator, store, _) = CreateTestServices();
        var controller = new WorkItemsController(mediator, store, dbContext);

        var createRequest = new CreateWorkItemRequest(
            Title: "Initial Story",
            Description: "Initial description\n\n**Acceptance Criteria (DoR):**\n- Initial criteria",
            Type: WorkItemType.UserStory,
            Priority: PriorityLevel.Medium,
            StoryPoints: 3,
            AssigneeId: null,
            SprintId: null,
            PrNumber: null,
            PrUrl: null,
            PrBranch: null,
            TargetBranch: "main"
        );

        var createResult = await controller.Create(createRequest, null, NoCancellation);
        var created = ExtractValue(createResult);

        var updateRequest = new UpdateWorkItemRequest(
            Title: "Valid Title",
            Description: "Updated description without acceptance criteria",
            Type: WorkItemType.UserStory,
            Priority: PriorityLevel.High,
            StoryPoints: 5,
            AssigneeId: null,
            SprintId: null,
            PrNumber: null,
            PrUrl: null,
            PrBranch: null,
            TargetBranch: "main"
        );

        var updateResult = await controller.Update(created.Id, updateRequest, NoCancellation);
        var badRequest = Assert.IsType<BadRequestObjectResult>(updateResult.Result);
        Assert.NotNull(badRequest.Value);
    }

    [Fact]
    public async Task WorkItemsController_UpdateQualityGates_WithCustomCriteriaChecks_PersistsResultsAndSyncsLegacyBooleans()
    {
        var (dbContext, mediator, store, _) = CreateTestServices();
        var controller = new WorkItemsController(mediator, store, dbContext);

        var item = new WorkItem
        {
            Id = Guid.NewGuid(),
            Key = "SP-101",
            Title = "Custom Quality Gates Feature",
            Type = WorkItemType.UserStory,
            Status = WorkItemStatus.InProgress,
            StoryPoints = 3
        };
        dbContext.WorkItems.Add(item);
        await dbContext.SaveChangesAsync();

        var customChecks = new Dictionary<string, bool>
        {
            ["dor-ac"] = true,
            ["dor-threat-model"] = true,
            ["dod-unit-tests"] = true,
            ["dod-perf-benchmarks"] = false
        };

        var request = new UpdateQualityGatesRequest(
            DorAcceptanceCriteria: true,
            DorDependencies: false,
            DorWireframe: false,
            DodUnitTests: true,
            DodPeerReview: false,
            DodMergedToMaster: false,
            DodStagingVerified: false,
            CustomCriteriaChecks: customChecks
        );

        var actionResult = await controller.UpdateQualityGates(item.Id, request, NoCancellation);
        var updatedDto = ExtractValue(actionResult);

        Assert.True(updatedDto.DorAcceptanceCriteriaDefined);
        Assert.True(updatedDto.DodUnitTestsPassed);
        Assert.NotNull(updatedDto.QualityGateResults);
        Assert.True(updatedDto.QualityGateResults["dor-threat-model"]);
        Assert.False(updatedDto.QualityGateResults["dod-perf-benchmarks"]);

        var inDb = await dbContext.WorkItems.FindAsync(item.Id);
        Assert.NotNull(inDb?.QualityGateResultsJson);
        Assert.Contains("\"dor-threat-model\":true", inDb.QualityGateResultsJson);
        Assert.Contains("\"dod-perf-benchmarks\":false", inDb.QualityGateResultsJson);
    }

    [Fact]
    public async Task WorkItemsController_UpdateQualityGates_NotFound_WhenItemDoesNotExist()
    {
        var (dbContext, mediator, store, _) = CreateTestServices();
        var controller = new WorkItemsController(mediator, store, dbContext);

        var request = new UpdateQualityGatesRequest(
            DorAcceptanceCriteria: true,
            DorDependencies: false,
            DorWireframe: false,
            DodUnitTests: true,
            DodPeerReview: false,
            DodMergedToMaster: false,
            DodStagingVerified: false
        );

        var actionResult = await controller.UpdateQualityGates(Guid.NewGuid(), request, NoCancellation);
        Assert.IsType<NotFoundResult>(actionResult.Result);
    }

    [Fact]
    public async Task WorkItemsController_GetAll_Pagination_ReturnsPageSlice()
    {
        var (dbContext, mediator, store, _) = CreateTestServices();
        var controller = new WorkItemsController(mediator, store, dbContext);

        var baseTime = DateTime.UtcNow;
        for (int index = 1; index <= 5; index++)
        {
            dbContext.WorkItems.Add(new WorkItem
            {
                Id = Guid.NewGuid(),
                Key = $"SP-{index}",
                Title = $"Work Item {index}",
                Description = $"Description {index}",
                Type = WorkItemType.TaskPbi,
                Priority = PriorityLevel.Medium,
                Status = WorkItemStatus.Backlog,
                CreatedAtUtc = baseTime.AddMinutes(index)
            });
        }
        await dbContext.SaveChangesAsync();

        var page1Result = await controller.GetAll(null, null, page: 1, pageSize: 2, cancellationToken: NoCancellation);
        var ok1 = Assert.IsType<OkObjectResult>(page1Result.Result);
        var page1Items = Assert.IsAssignableFrom<IEnumerable<WorkItemDto>>(ok1.Value).ToList();
        Assert.Equal(2, page1Items.Count);
        Assert.Equal("Work Item 5", page1Items[0].Title);
        Assert.Equal("Work Item 4", page1Items[1].Title);

        var page2Result = await controller.GetAll(null, null, page: 2, pageSize: 2, cancellationToken: NoCancellation);
        var ok2 = Assert.IsType<OkObjectResult>(page2Result.Result);
        var page2Items = Assert.IsAssignableFrom<IEnumerable<WorkItemDto>>(ok2.Value).ToList();
        Assert.Equal(2, page2Items.Count);
        Assert.Equal("Work Item 3", page2Items[0].Title);
        Assert.Equal("Work Item 2", page2Items[1].Title);

        var page3Result = await controller.GetAll(null, null, page: 3, pageSize: 2, cancellationToken: NoCancellation);
        var ok3 = Assert.IsType<OkObjectResult>(page3Result.Result);
        var page3Items = Assert.IsAssignableFrom<IEnumerable<WorkItemDto>>(ok3.Value).ToList();
        Assert.Single(page3Items);
        Assert.Equal("Work Item 1", page3Items[0].Title);
    }
}
