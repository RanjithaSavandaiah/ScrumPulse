namespace ScrumPulse.Tests.Controllers;

using Microsoft.AspNetCore.Mvc;
using ScrumPulse.Api.Controllers;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using ScrumPulse.Infrastructure.Services;
using Xunit;

public partial class ControllerTests
{
    [Fact]
    public async Task LeavesController_SubmitAndGetCapacity_Succeeds()
    {
        var (dbContext, _, _, _) = CreateTestServices();
        var sprint = new Sprint { Id = Guid.NewGuid(), Name = "Sprint 1", StartDate = DateTime.UtcNow, EndDate = DateTime.UtcNow.AddDays(10) };
        var member = new TeamMember { Id = Guid.NewGuid(), Name = "Rohan Verma", IsActive = true };
        dbContext.Sprints.Add(sprint);
        dbContext.TeamMembers.Add(member);
        await dbContext.SaveChangesAsync();

        var metricsService = new MetricsCalculatorService(dbContext);
        var controller = new LeavesController(TestMediator.For(dbContext), metricsService, new TenantContext());

        var request = new SubmitLeaveRequest(
            TeamMemberId: member.Id,
            StartDate: DateTime.UtcNow,
            EndDate: DateTime.UtcNow.AddDays(2),
            Reason: "Medical checkup",
            LeaveType: "Sick Leave",
            Location: "Bangalore Offshore"
        );

        var submitResult = await controller.Submit(request, NoCancellation);
        var leaveDto = ExtractValue(submitResult);
        Assert.Equal("Rohan Verma", leaveDto.TeamMemberName);
        Assert.Equal("Sick Leave", leaveDto.LeaveType);

        var capacityResult = await controller.GetCapacity(sprint.Id, NoCancellation);
        var capacityDto = ExtractValue(capacityResult);
        Assert.NotNull(capacityDto);
    }

    [Theory]
    [InlineData("Sick Leave", "Sick Leave", LeaveCategory.SickLeave)]
    [InlineData("SickLeave", "Sick Leave", LeaveCategory.SickLeave)]
    [InlineData("Comp Off", "Comp Off", LeaveCategory.CompensatoryOff)]
    [InlineData("CompensatoryOff", "Comp Off", LeaveCategory.CompensatoryOff)]
    [InlineData("Offshore Public Holiday", "Offshore Public Holiday", LeaveCategory.PublicHoliday)]
    [InlineData("PublicHoliday", "Offshore Public Holiday", LeaveCategory.PublicHoliday)]
    [InlineData("Privilege Leave", "Privilege Leave", LeaveCategory.PrivilegeLeave)]
    [InlineData("PrivilegeLeave", "Privilege Leave", LeaveCategory.PrivilegeLeave)]
    public async Task LeavesController_LeaveType_ParsingAndFormatting_PreservesSelectedCategory(string inputType, string expectedDtoType, LeaveCategory expectedCategory)
    {
        var (dbContext, _, _, _) = CreateTestServices();
        var member = new TeamMember { Id = Guid.NewGuid(), Name = "Category Tester", IsActive = true };
        dbContext.TeamMembers.Add(member);
        await dbContext.SaveChangesAsync();

        var metricsService = new MetricsCalculatorService(dbContext);
        var controller = new LeavesController(TestMediator.For(dbContext), metricsService, new TenantContext());

        var request = new SubmitLeaveRequest(
            TeamMemberId: member.Id,
            StartDate: DateTime.UtcNow,
            EndDate: DateTime.UtcNow.AddDays(1),
            Reason: "Testing Category",
            LeaveType: inputType,
            Location: "Offshore"
        );

        var submitResult = await controller.Submit(request, NoCancellation);
        var leaveDto = ExtractValue(submitResult);

        Assert.Equal(expectedDtoType, leaveDto.LeaveType);

        var inDb = await dbContext.TeamLeaves.FindAsync(leaveDto.Id);
        Assert.NotNull(inDb);
        Assert.Equal(expectedCategory, inDb.LeaveType);
    }

    [Fact]
    public async Task LeavesController_Submit_Update_Delete_AndValidation_Succeed()
    {
        var (dbContext, _, _, _) = CreateTestServices();
        var member = new TeamMember { Id = Guid.NewGuid(), Name = "Dev Tester", IsActive = true };
        dbContext.TeamMembers.Add(member);
        await dbContext.SaveChangesAsync();

        var metricsService = new MetricsCalculatorService(dbContext);
        var controller = new LeavesController(TestMediator.For(dbContext), metricsService, new TenantContext());

        var submitRequest = new SubmitLeaveRequest(
            TeamMemberId: member.Id,
            StartDate: new DateTime(2026, 8, 28),
            EndDate: new DateTime(2026, 8, 26),
            Reason: null,
            LeaveType: "Privilege Leave",
            Location: "Offshore"
        );

        var submitResult = await controller.Submit(submitRequest, NoCancellation);
        var leaveDto = ExtractValue(submitResult);
        Assert.NotNull(leaveDto);
        Assert.Equal(member.Id, leaveDto.TeamMemberId);
        Assert.Equal("Planned Leave", leaveDto.Reason);
        Assert.True(leaveDto.EndDate >= leaveDto.StartDate);

        var allResult = await controller.GetAll(cancellationToken: NoCancellation);
        var allOk = Assert.IsType<OkObjectResult>(allResult.Result);
        var allList = Assert.IsAssignableFrom<IEnumerable<TeamLeaveDto>>(allOk.Value);
        Assert.Single(allList);

        var updateRequest = new SubmitLeaveRequest(
            TeamMemberId: member.Id,
            StartDate: new DateTime(2026, 8, 28),
            EndDate: new DateTime(2026, 8, 30),
            Reason: "Vacation with family",
            LeaveType: "Privilege Leave",
            Location: "Bangalore Offshore"
        );
        var updateResult = await controller.Update(leaveDto.Id, updateRequest, NoCancellation);
        var updatedDto = ExtractValue(updateResult);
        Assert.Equal("Vacation with family", updatedDto.Reason);
        Assert.Equal(new DateTime(2026, 8, 30), updatedDto.EndDate);

        var deleteResult = await controller.Delete(leaveDto.Id, NoCancellation);
        Assert.IsType<NoContentResult>(deleteResult);

        var afterDelete = await controller.GetAll(cancellationToken: NoCancellation);
        var afterDeleteOk = Assert.IsType<OkObjectResult>(afterDelete.Result);
        var afterDeleteList = Assert.IsAssignableFrom<IEnumerable<TeamLeaveDto>>(afterDeleteOk.Value);
        Assert.Empty(afterDeleteList);
    }

    [Fact]
    public async Task LeavesController_CalendarYear_And_CustomDateRange_Filtering_Works()
    {
        var (dbContext, _, _, _) = CreateTestServices();
        var member = new TeamMember { Id = Guid.NewGuid(), Name = "Dev One", Role = RoleType.Developer, IsActive = true };
        dbContext.TeamMembers.Add(member);

        var leave2025 = new TeamLeave
        {
            Id = Guid.NewGuid(),
            TeamMemberId = member.Id,
            StartDate = new DateTime(2025, 11, 1, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2025, 11, 3, 23, 59, 59, DateTimeKind.Utc),
            Reason = "Winter Break 2025",
            LeaveType = LeaveCategory.PrivilegeLeave,
            IsApproved = true
        };

        var leave2026Early = new TeamLeave
        {
            Id = Guid.NewGuid(),
            TeamMemberId = member.Id,
            StartDate = new DateTime(2026, 3, 10, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2026, 3, 12, 23, 59, 59, DateTimeKind.Utc),
            Reason = "Spring Leave 2026",
            LeaveType = LeaveCategory.PrivilegeLeave,
            IsApproved = true
        };

        var leave2026Autumn = new TeamLeave
        {
            Id = Guid.NewGuid(),
            TeamMemberId = member.Id,
            StartDate = new DateTime(2026, 9, 5, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2026, 9, 7, 23, 59, 59, DateTimeKind.Utc),
            Reason = "Autumn Leave 2026",
            LeaveType = LeaveCategory.SickLeave,
            IsApproved = true
        };

        dbContext.TeamLeaves.AddRange(leave2025, leave2026Early, leave2026Autumn);
        await dbContext.SaveChangesAsync(NoCancellation);

        var metricsService = new MetricsCalculatorService(dbContext);
        var controller = new LeavesController(TestMediator.For(dbContext), metricsService, new TenantContext());

        var year2026Result = await controller.GetAll(year: 2026, cancellationToken: NoCancellation);
        var year2026Ok = Assert.IsType<OkObjectResult>(year2026Result.Result);
        var year2026List = Assert.IsAssignableFrom<IEnumerable<TeamLeaveDto>>(year2026Ok.Value).ToList();
        Assert.Equal(2, year2026List.Count);
        Assert.All(year2026List, leave => Assert.Equal(2026, leave.StartDate.Year));

        var year2025Result = await controller.GetAll(year: 2025, cancellationToken: NoCancellation);
        var year2025Ok = Assert.IsType<OkObjectResult>(year2025Result.Result);
        var year2025List = Assert.IsAssignableFrom<IEnumerable<TeamLeaveDto>>(year2025Ok.Value).ToList();
        Assert.Single(year2025List);
        Assert.Equal("Winter Break 2025", year2025List[0].Reason);

        var customRangeResult = await controller.GetAll(
            startDate: new DateTime(2026, 9, 1),
            endDate: new DateTime(2026, 9, 30),
            cancellationToken: NoCancellation
        );
        var customRangeOk = Assert.IsType<OkObjectResult>(customRangeResult.Result);
        var customList = Assert.IsAssignableFrom<IEnumerable<TeamLeaveDto>>(customRangeOk.Value).ToList();
        Assert.Single(customList);
        Assert.Equal("Autumn Leave 2026", customList[0].Reason);
    }

    [Fact]
    public async Task LeavesController_Submit_PreservesCreatedByRole_Developer()
    {
        var (dbContext, _, _, _) = CreateTestServices();
        var member = new TeamMember { Id = Guid.NewGuid(), Name = "Dev User", Role = RoleType.Developer, IsActive = true };
        dbContext.TeamMembers.Add(member);
        await dbContext.SaveChangesAsync();

        var metricsService = new MetricsCalculatorService(dbContext);
        var controller = new LeavesController(TestMediator.For(dbContext), metricsService, new TenantContext());

        var request = new SubmitLeaveRequest(
            TeamMemberId: member.Id,
            StartDate: DateTime.UtcNow,
            EndDate: DateTime.UtcNow.AddDays(1),
            Reason: "Medical appointment",
            LeaveType: "Sick Leave",
            Location: "Offshore",
            CreatedBy: "Developer"
        );

        var result = await controller.Submit(request, NoCancellation);
        var leaveDto = ExtractValue(result);

        Assert.Equal("Developer", leaveDto.CreatedBy);

        var leaveInDb = await dbContext.TeamLeaves.FindAsync(leaveDto.Id);
        Assert.NotNull(leaveInDb);
        Assert.Equal("Developer", leaveInDb.CreatedBy);
    }

    [Fact]
    public async Task LeavesController_Submit_WithoutMember_ReturnsBadRequest()
    {
        var (dbContext, _, _, _) = CreateTestServices();
        var metricsService = new MetricsCalculatorService(dbContext);
        var controller = new LeavesController(TestMediator.For(dbContext), metricsService, new TenantContext());

        var request = new SubmitLeaveRequest(Guid.Empty, DateTime.UtcNow, DateTime.UtcNow.AddDays(1), "Vacation", "Planned Leave", "Offshore");
        var result = await controller.Submit(request, NoCancellation);
        var badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.NotNull(badRequest.Value);
    }
}
