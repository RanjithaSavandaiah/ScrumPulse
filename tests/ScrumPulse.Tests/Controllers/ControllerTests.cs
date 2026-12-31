namespace ScrumPulse.Tests.Controllers;

using ScrumPulse.Tests.AI;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ScrumPulse.Api.Controllers;
using ScrumPulse.Application.CQRS;
using ScrumPulse.Application.CQRS.Blockers;
using ScrumPulse.Application.CQRS.Sprints;
using ScrumPulse.Application.CQRS.WorkItems;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Sagas.WorkItemCompletion;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Persistence;
using ScrumPulse.Infrastructure.Repositories;
using ScrumPulse.Infrastructure.Services;
using Xunit;

public partial class ControllerTests
{
    private static readonly CancellationToken NoCancellation = CancellationToken.None;

    private (AppDbContext db, IMediator mediator, IIdempotencyStore store, IUnitOfWork uow) CreateTestServices()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: $"ScrumPulse_ControllerTestDb_{Guid.NewGuid()}")
            .Options;

        var dbContext = new AppDbContext(options);
        var eventDispatcher = new DomainEventDispatcher(
            new ServiceCollection().BuildServiceProvider(),
            NullLogger<DomainEventDispatcher>.Instance);
        var uow = new EfUnitOfWork(dbContext, eventDispatcher, NullLogger<EfUnitOfWork>.Instance);
        var store = new MemoryIdempotencyStore();

        var step1 = new ValidateQualityGatesStep(uow);
        var step2 = new TransitionWorkItemStatusStep(uow);
        var step3 = new RecalculateSprintVelocityStep(uow);
        var saga = new WorkItemCompletionSaga(step1, step2, step3, uow);

        var services = new ServiceCollection();
        services.AddSingleton<IUnitOfWork>(uow);
        services.AddSingleton(saga);
        services.AddSingleton<IQueryHandler<GetWorkItemsQuery, IEnumerable<WorkItemDto>>>(new GetWorkItemsQueryHandler(uow));
        services.AddSingleton<ICommandHandler<CreateWorkItemCommand, WorkItemDto>>(new CreateWorkItemCommandHandler(uow));
        services.AddSingleton<ICommandHandler<AdvanceWorkItemStageCommand, WorkItemDto>>(new AdvanceWorkItemStageCommandHandler(uow, saga));
        services.AddSingleton<IQueryHandler<GetBlockersQuery, IEnumerable<BlockerDto>>>(new GetBlockersQueryHandler(uow));
        services.AddSingleton<ICommandHandler<CreateBlockerCommand, BlockerDto>>(new CreateBlockerCommandHandler(uow));
        services.AddSingleton<ICommandHandler<ResolveBlockerCommand, BlockerDto?>>(new ResolveBlockerCommandHandler(uow));
        services.AddSingleton<ICommandHandler<UpdateBlockerCommand, BlockerDto?>>(new UpdateBlockerCommandHandler(uow));
        services.AddSingleton<ICommandHandler<DeleteBlockerCommand, bool>>(new DeleteBlockerCommandHandler(uow));
        services.AddSingleton<IQueryHandler<GetSprintsQuery, IEnumerable<SprintDto>>>(new GetSprintsQueryHandler(dbContext));
        services.AddSingleton<ICommandHandler<CreateSprintCommand, SprintDto>>(new CreateSprintCommandHandler(dbContext));
        services.AddSingleton<ICommandHandler<UpdateSprintCommand, SprintDto?>>(new UpdateSprintCommandHandler(dbContext));
        services.AddSingleton<ICommandHandler<DeleteSprintCommand, bool>>(new DeleteSprintCommandHandler(dbContext));
        services.AddSingleton<ICommandHandler<ActivateSprintCommand, SprintDto?>>(new ActivateSprintCommandHandler(dbContext));
        services.AddSingleton<ICommandHandler<UpdateConfidenceCommand, SprintDto?>>(new UpdateConfidenceCommandHandler(dbContext));

        var provider = services.BuildServiceProvider();
        var mediator = new AppMediator(provider);

        return (dbContext, mediator, store, uow);
    }

    private T ExtractValue<T>(ActionResult<T> actionResult) where T : class
    {
        if (actionResult.Value != null) return actionResult.Value;
        if (actionResult.Result is OkObjectResult okResult && okResult.Value is T directValue) return directValue;
        if (actionResult.Result is CreatedAtActionResult createdResult && createdResult.Value is T createdValue) return createdValue;
        throw new InvalidOperationException($"Could not extract value of type {typeof(T).Name} from ActionResult");
    }

    [Fact]
    public async Task StandupsController_SubmitAndGetAll_Succeeds()
    {
        var (dbContext, _, _, _) = CreateTestServices();
        var controller = new StandupsController(TestMediator.For(dbContext), TestMediator.Pin());
        var member = new TeamMember { Id = Guid.NewGuid(), Name = "Aarav Gupta" };
        dbContext.TeamMembers.Add(member);
        await dbContext.SaveChangesAsync();

        var request = new SubmitStandupRequest(
            TeamMemberId: member.Id,
            YesterdaySummary: "Created Dockerfile",
            TodayPlan: "Setup CI GitHub Actions",
            BlockersText: "None",
            MoodScore: 5,
            SprintId: null
        );

        var submitResult = await controller.Submit(request, NoCancellation);
        var standupDto = ExtractValue(submitResult);
        Assert.Equal("Aarav Gupta", standupDto.TeamMemberName);

        var allResult = await controller.GetAll(cancellationToken: NoCancellation);
        var allOk = Assert.IsType<OkObjectResult>(allResult.Result);
        var standups = Assert.IsAssignableFrom<IEnumerable<DailyStandupDto>>(allOk.Value);
        Assert.Single(standups);
    }

    [Fact]
    public async Task MonthlyFeedbackController_SubmitAndGetAll_Succeeds()
    {
        var (dbContext, _, _, _) = CreateTestServices();
        var controller = new MonthlyFeedbackController(dbContext);
        var member = new TeamMember { Id = Guid.NewGuid(), Name = "Deepa Nair" };
        dbContext.TeamMembers.Add(member);
        await dbContext.SaveChangesAsync();

        var request = new SubmitMonthlyFeedbackRequest(
            TeamMemberId: member.Id,
            MonthYear: "August 2026",
            ScrumMasterFeedback: "Outstanding sprint cadence",
            CdlFeedback: "Ready for a senior role",
            ClientFeedback: "Strong communication during demo",
            SelfReflection: "Met all velocity goals",
            SmRating: 9,
            HappinessIndex: 9,
            ActionItems: "Lead next architectural spike",
            NextMonthGoals: "Deliver microservice refactoring"
        );

        var submitResult = await controller.Submit(request, NoCancellation);
        var feedbackDto = ExtractValue(submitResult);
        Assert.Equal(9, feedbackDto.SmRating);

        var allResult = await controller.GetAll(null, NoCancellation);
        var allOk = Assert.IsType<OkObjectResult>(allResult.Result);
        var feedbacks = Assert.IsAssignableFrom<IEnumerable<MonthlyFeedbackDto>>(allOk.Value);
        Assert.Single(feedbacks);
    }

    [Fact]
    public async Task RetrospectivesController_CardsAndActions_Succeed()
    {
        var (dbContext, _, _, _) = CreateTestServices();
        var controller = new RetrospectivesController(dbContext);

        var cardRequest = new CreateRetroCardRequest(
            SprintId: null,
            Category: RetroCategory.Ideas,
            Content: "Use Playwright for end-to-end testing",
            AuthorId: null,
            IsAnonymous: true
        );
        var cardResult = await controller.CreateCard(cardRequest, NoCancellation);
        var cardDto = ExtractValue(cardResult);
        Assert.Equal("Anonymous", cardDto.AuthorName);

        var voteResult = await controller.VoteCard(cardDto.Id, NoCancellation);
        var voteOk = Assert.IsType<OkObjectResult>(voteResult);
        Assert.NotNull(voteOk.Value);

        var updateCardRequest = new UpdateRetroCardRequest(
            SprintId: null,
            Category: RetroCategory.WentWell,
            Content: "Updated: Use Playwright and Cypress for test suites",
            AuthorId: null,
            IsAnonymous: true
        );
        var updateCardResult = await controller.UpdateCard(cardDto.Id, updateCardRequest, NoCancellation);
        var updatedCardDto = ExtractValue(updateCardResult);
        Assert.Equal("Updated: Use Playwright and Cypress for test suites", updatedCardDto.Content);

        var actionRequest = new CreateRetroActionItemRequest(
            SprintId: null,
            Title: "Setup Playwright scaffold",
            AssigneeId: null,
            DueDate: DateTime.UtcNow.AddDays(7)
        );
        var actionResult = await controller.CreateActionItem(actionRequest, NoCancellation);
        var actionDto = ExtractValue(actionResult);
        Assert.False(actionDto.IsCompleted);

        var updateActionRequest = new UpdateRetroActionItemRequest(
            SprintId: null,
            Title: "Setup Playwright scaffold and CI steps",
            AssigneeId: null,
            DueDate: DateTime.UtcNow.AddDays(10),
            IsCompleted: true
        );
        var updateActionResult = await controller.UpdateActionItem(actionDto.Id, updateActionRequest, NoCancellation);
        var updatedActionDto = ExtractValue(updateActionResult);
        Assert.True(updatedActionDto.IsCompleted);
        Assert.Equal("Setup Playwright scaffold and CI steps", updatedActionDto.Title);

        var toggleResult = await controller.ToggleActionItem(actionDto.Id, NoCancellation);
        var toggleOk = Assert.IsType<OkObjectResult>(toggleResult.Result);
        Assert.NotNull(toggleOk.Value);

        var delCardResult = await controller.DeleteCard(cardDto.Id, NoCancellation);
        Assert.IsType<NoContentResult>(delCardResult);

        var delActionResult = await controller.DeleteActionItem(actionDto.Id, NoCancellation);
        Assert.IsType<NoContentResult>(delActionResult);
    }

    [Fact]
    public async Task KudosController_SendAndReaction_Succeeds()
    {
        var (dbContext, _, _, _) = CreateTestServices();
        var controller = new KudosController(dbContext);
        var sender = new TeamMember { Id = Guid.NewGuid(), Name = "Alice Lead" };
        var receiver = new TeamMember { Id = Guid.NewGuid(), Name = "Bob Dev" };
        dbContext.TeamMembers.AddRange(sender, receiver);
        await dbContext.SaveChangesAsync();

        var request = new SendKudosRequest(
            SenderId: sender.Id,
            ReceiverId: receiver.Id,
            Badge: BadgeType.QualityGuardian,
            Message: "Zero escaped defects in sprint!"
        );

        var sendResult = await controller.Send(request, NoCancellation);
        var kudosDto = ExtractValue(sendResult);
        Assert.Equal("Alice Lead", kudosDto.SenderName);

        var reactionResult = await controller.AddReaction(kudosDto.Id, "🚀", null, NoCancellation);
        var reactionOk = Assert.IsType<OkObjectResult>(reactionResult);
        var updatedKudos = Assert.IsType<KudosDto>(reactionOk.Value);
        Assert.Equal(1, updatedKudos.ReactionEmojis["🚀"]);
    }

    [Fact]
    public async Task TechHubController_ReturnsDebtAndTalks()
    {
        var (dbContext, _, _, _) = CreateTestServices();
        var controller = new TechHubController(dbContext);
        var presenter = new TeamMember { Id = Guid.NewGuid(), Name = "Priya" };
        dbContext.TeamMembers.Add(presenter);
        dbContext.TechDebtItems.Add(new TechDebtItem { Title = "Upgrade packages", Severity = TechDebtSeverity.Low });
        dbContext.TechTalkLogs.Add(new TechTalkLog { Topic = "Angular Signals", PresenterId = presenter.Id });
        await dbContext.SaveChangesAsync();

        var debtResult = await controller.GetTechDebt(NoCancellation);
        var debtOk = Assert.IsType<OkObjectResult>(debtResult.Result);
        var debts = Assert.IsAssignableFrom<IEnumerable<TechDebtItemDto>>(debtOk.Value);
        Assert.Single(debts);

        var talksResult = await controller.GetTechTalks(NoCancellation);
        var talksOk = Assert.IsType<OkObjectResult>(talksResult.Result);
        var talks = Assert.IsAssignableFrom<IEnumerable<TechTalkLogDto>>(talksOk.Value);
        Assert.Single(talks);
    }

    [Fact]
    public async Task ExecutiveReportsController_ReturnsReportForSprint()
    {
        var (dbContext, _, _, _) = CreateTestServices();
        var sprint = new Sprint { Id = Guid.NewGuid(), Name = "Sprint 10" };
        dbContext.Sprints.Add(sprint);
        await dbContext.SaveChangesAsync();

        var metricsService = new MetricsCalculatorService(dbContext);
        var controller = new ExecutiveReportsController(metricsService, new ExportService(dbContext));

        var reportResult = await controller.GetSprintReport(sprint.Id);
        var reportOk = Assert.IsType<OkObjectResult>(reportResult.Result);
        var reportDto = Assert.IsType<ExecutiveReportDto>(reportOk.Value);
        Assert.Equal("Sprint 10", reportDto.SprintName);

        var exportResult = await controller.ExportJson();
        var fileResult = Assert.IsAssignableFrom<FileResult>(exportResult);
        Assert.Equal("application/json", fileResult.ContentType);

        var workItem = new WorkItem
        {
            Id = Guid.NewGuid(),
            Key = "SP-101",
            Title = "Implement Stage Telemetry",
            Type = WorkItemType.UserStory,
            Status = WorkItemStatus.InProgress,
            Priority = PriorityLevel.High,
            StoryPoints = 5,
            SprintId = sprint.Id,
            PickedUpAtUtc = new DateTime(2026, 9, 1, 10, 0, 0, DateTimeKind.Utc),
            PrCreatedAtUtc = new DateTime(2026, 9, 2, 14, 0, 0, DateTimeKind.Utc)
        };
        dbContext.WorkItems.Add(workItem);
        await dbContext.SaveChangesAsync();

        var csvResult = await controller.ExportSprintCsv(sprint.Id);
        var csvFile = Assert.IsType<FileContentResult>(csvResult);
        Assert.Equal("text/csv", csvFile.ContentType);
        var csvContent = System.Text.Encoding.UTF8.GetString(csvFile.FileContents);
        Assert.Contains("PickedUpAtUtc", csvContent);
        Assert.Contains("PrCreatedAtUtc", csvContent);
        Assert.Contains("PrApprovedAtUtc", csvContent);
        Assert.Contains("PrMergedAtUtc", csvContent);
        Assert.Contains("QaStartedAtUtc", csvContent);
        Assert.Contains("CompletedAtUtc", csvContent);
        Assert.Contains("2026-09-01T10:00:00", csvContent);
    }

    [Fact]
    public async Task AiCoachController_ReturnsAiSuggestions()
    {
        var (dbContext, _, store, _) = CreateTestServices();
        var aiService = AiTestHarness.CreateService(dbContext, store);
        var controller = new AiCoachController(aiService);

        var indResult = await controller.GetIndividual(Guid.NewGuid(), NoCancellation);
        var indOk = Assert.IsType<OkObjectResult>(indResult.Result);
        var indDto = Assert.IsType<AiSuggestionResponse>(indOk.Value);
        Assert.NotNull(indDto);

        var projResult = await controller.GetProject(Guid.NewGuid(), NoCancellation);
        var projOk = Assert.IsType<OkObjectResult>(projResult.Result);
        var projDto = Assert.IsType<AiSuggestionResponse>(projOk.Value);
        Assert.NotNull(projDto);

        var compResult = await controller.GetCompany(NoCancellation);
        var compOk = Assert.IsType<OkObjectResult>(compResult.Result);
        var compDto = Assert.IsType<AiSuggestionResponse>(compOk.Value);
        Assert.NotNull(compDto);

        var chatResult = await controller.Chat(new CopilotChatRequest("Tell me about velocity", "ScrumMaster"), NoCancellation);
        var chatOk = Assert.IsType<OkObjectResult>(chatResult.Result);
        var chatDto = Assert.IsType<CopilotChatResponse>(chatOk.Value);
        Assert.NotEmpty(chatDto.Answer);
    }

    [Fact]
    public async Task SprintsController_And_TeamMembersController_ReturnData()
    {
        var (dbContext, mediator, _, _) = CreateTestServices();
        var sprint = new Sprint { Id = Guid.NewGuid(), Name = "Active Sprint", IsActive = true };
        var member = new TeamMember { Id = Guid.NewGuid(), Name = "John Member", IsActive = true };
        dbContext.Sprints.Add(sprint);
        dbContext.TeamMembers.Add(member);
        await dbContext.SaveChangesAsync();

        var sprintsController = new SprintsController(mediator);
        var membersController = new TeamMembersController(dbContext);

        var allSprintsResult = await sprintsController.GetAll(NoCancellation);
        var allSprintsOk = Assert.IsType<OkObjectResult>(allSprintsResult.Result);
        var allSprintsList = Assert.IsAssignableFrom<IEnumerable<SprintDto>>(allSprintsOk.Value);
        Assert.Single(allSprintsList);

        var membersResult = await membersController.GetAll(cancellationToken: NoCancellation);
        var membersOk = Assert.IsType<OkObjectResult>(membersResult.Result);
        var membersList = Assert.IsAssignableFrom<IEnumerable<TeamMember>>(membersOk.Value);
        Assert.Single(membersList);
    }

    [Fact]
    public async Task TeamMembersController_SquadFiltering_And_AssignSquad_WorkCorrectly()
    {
        var (dbContext, _, _, _) = CreateTestServices();
        var squadA = Guid.NewGuid();
        var squadB = Guid.NewGuid();

        var member1 = new TeamMember { Id = Guid.NewGuid(), Name = "Member A", Role = RoleType.Developer, TeamId = squadA, IsActive = true };
        var member2 = new TeamMember { Id = Guid.NewGuid(), Name = "Member B", Role = RoleType.QaEngineer, TeamId = squadB, IsActive = true };
        var member3 = new TeamMember { Id = Guid.NewGuid(), Name = "Member C", Role = RoleType.Developer, TeamId = null, IsActive = true };
        dbContext.TeamMembers.AddRange(member1, member2, member3);
        await dbContext.SaveChangesAsync();

        var controller = new TeamMembersController(dbContext);

        var squadAResult = await controller.GetAll(teamId: squadA, cancellationToken: NoCancellation);
        var squadAOk = Assert.IsType<OkObjectResult>(squadAResult.Result);
        var squadAList = Assert.IsAssignableFrom<IEnumerable<TeamMember>>(squadAOk.Value).ToList();
        Assert.Single(squadAList);
        Assert.Equal("Member A", squadAList[0].Name);

        var squadBResult = await controller.GetAll(teamId: squadB, cancellationToken: NoCancellation);
        var squadBOk = Assert.IsType<OkObjectResult>(squadBResult.Result);
        var squadBList = Assert.IsAssignableFrom<IEnumerable<TeamMember>>(squadBOk.Value).ToList();
        Assert.Single(squadBList);
        Assert.Equal("Member B", squadBList[0].Name);

        var allResult = await controller.GetAll(all: true, cancellationToken: NoCancellation);
        var allOk = Assert.IsType<OkObjectResult>(allResult.Result);
        var allList = Assert.IsAssignableFrom<IEnumerable<TeamMember>>(allOk.Value).ToList();
        Assert.Equal(3, allList.Count);

        var assignResult = await controller.AssignSquad(member3.Id, new AssignMemberSquadRequest(squadA), NoCancellation);
        var assignOk = Assert.IsType<OkObjectResult>(assignResult.Result);
        var assignedMember = Assert.IsType<TeamMember>(assignOk.Value);
        Assert.Equal(squadA, assignedMember.TeamId);

        var squadAAfterResult = await controller.GetAll(teamId: squadA, cancellationToken: NoCancellation);
        var squadAAfterList = Assert.IsAssignableFrom<IEnumerable<TeamMember>>(((OkObjectResult)squadAAfterResult.Result!).Value).ToList();
        Assert.Equal(2, squadAAfterList.Count);
    }

    [Fact]
    public async Task TeamPerformance_WhenNoSprints_Returns_NoDataToAnalyze()
    {
        var (dbContext, _, _, _) = CreateTestServices();
        var service = new TeamPerformanceService(dbContext, new TenantContext());
        var controller = new TeamPerformanceController(service);

        var result = await controller.GetSummary(6, NoCancellation);
        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var summary = Assert.IsType<TeamPerformanceSummaryDto>(okResult.Value);

        Assert.Equal(0, summary.SprintsAnalyzed);
        Assert.Equal("N/A", summary.PerformanceGrade);
        Assert.Equal(0, summary.OverallScore);
        Assert.Empty(summary.Metrics);
        Assert.Empty(summary.Highlights);
        Assert.Empty(summary.SprintSnapshots);
        Assert.Equal("No Data", summary.Engagement.EngagementGrade);
        Assert.Equal("There are no completed sprints yet.", summary.Headline);
    }

    [Fact]
    public async Task StandupsController_Submit_WithoutMember_ReturnsBadRequest()
    {
        var (dbContext, _, _, _) = CreateTestServices();
        var controller = new StandupsController(TestMediator.For(dbContext), TestMediator.Pin());

        var request = new SubmitStandupRequest(Guid.Empty, "Did work", "Will do work", "None", 5, null);
        var result = await controller.Submit(request, NoCancellation);
        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.NotNull(badRequest.Value);
    }

    [Fact]
    public async Task StandupsController_Submit_WithoutYesterday_ReturnsBadRequest()
    {
        var (dbContext, _, _, _) = CreateTestServices();
        var controller = new StandupsController(TestMediator.For(dbContext), TestMediator.Pin());

        var request = new SubmitStandupRequest(Guid.NewGuid(), "   ", "Will do work", "None", 5, null);
        var result = await controller.Submit(request, NoCancellation);
        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.NotNull(badRequest.Value);
    }

    [Fact]
    public async Task StandupsController_Submit_WithoutToday_ReturnsBadRequest()
    {
        var (dbContext, _, _, _) = CreateTestServices();
        var controller = new StandupsController(TestMediator.For(dbContext), TestMediator.Pin());

        var request = new SubmitStandupRequest(Guid.NewGuid(), "Did work", "", "None", 5, null);
        var result = await controller.Submit(request, NoCancellation);
        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.NotNull(badRequest.Value);
    }
}
