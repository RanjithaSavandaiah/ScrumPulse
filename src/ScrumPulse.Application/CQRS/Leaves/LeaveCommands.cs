namespace ScrumPulse.Application.CQRS.Leaves;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.CQRS.Holidays;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Mapping;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;

public record GetLeavesQuery(
    Guid? MemberId = null,
    int? Year = null,
    int? Month = null,
    DateTime? StartDate = null,
    DateTime? EndDate = null
) : IQuery<IEnumerable<TeamLeaveDto>>;

public class GetLeavesQueryHandler(IAppDbContext dbContext) : IQueryHandler<GetLeavesQuery, IEnumerable<TeamLeaveDto>>
{
    private const int MinValidCalendarYear = 2000;
    private const int MinCalendarMonth = 1;
    private const int MaxCalendarMonth = 12;

    public async Task<IEnumerable<TeamLeaveDto>> HandleAsync(GetLeavesQuery query, CancellationToken cancellationToken = default)
    {
        var dbQuery = dbContext.TeamLeaves
            .Include(leave => leave.TeamMember)
            .AsQueryable();

        if (query.MemberId.HasValue)
            dbQuery = dbQuery.Where(teamLeave => teamLeave.TeamMemberId == query.MemberId.Value);

        if (query.StartDate.HasValue && query.EndDate.HasValue)
        {
            var windowStartUtc = DateTime.SpecifyKind(query.StartDate.Value.Date, DateTimeKind.Utc);
            var windowEndUtc = DateTime.SpecifyKind(query.EndDate.Value.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);
            dbQuery = dbQuery.Where(teamLeave => teamLeave.StartDate <= windowEndUtc && teamLeave.EndDate >= windowStartUtc);
        }
        else if (query.Year.HasValue && query.Month.HasValue && query.Year.Value >= MinValidCalendarYear && query.Month.Value >= MinCalendarMonth && query.Month.Value <= MaxCalendarMonth)
        {
            var startOfMonth = new DateTime(query.Year.Value, query.Month.Value, 1, 0, 0, 0, DateTimeKind.Utc);
            var endOfMonth = startOfMonth.AddMonths(1).AddTicks(-1);
            dbQuery = dbQuery.Where(teamLeave => teamLeave.StartDate <= endOfMonth && teamLeave.EndDate >= startOfMonth);
        }
        else if (query.Year.HasValue && query.Year.Value >= MinValidCalendarYear)
        {
            var startOfYear = new DateTime(query.Year.Value, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var endOfYear = new DateTime(query.Year.Value, 12, 31, 23, 59, 59, 999, DateTimeKind.Utc);
            dbQuery = dbQuery.Where(teamLeave => teamLeave.StartDate <= endOfYear && teamLeave.EndDate >= startOfYear);
        }

        var list = await dbQuery
            .OrderByDescending(leave => leave.StartDate)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var holidays = await dbContext.LoadHolidayCalendarAsync(cancellationToken);
        return list.Select(leave => leave.ToDto(holidays));
    }
}

public record SubmitLeaveCommand(SubmitLeaveRequest Request, string? CurrentUser = null) : ICommand<Result<TeamLeaveDto>>;

public class SubmitLeaveCommandHandler(IAppDbContext dbContext) : ICommandHandler<SubmitLeaveCommand, Result<TeamLeaveDto>>
{
    public async Task<Result<TeamLeaveDto>> HandleAsync(SubmitLeaveCommand command, CancellationToken cancellationToken = default)
    {
        var request = command.Request;
        if (request.TeamMemberId == Guid.Empty)
        {
            return new Invalid("Please select a squad member");
        }

        var startDate = DateTime.SpecifyKind(request.StartDate, DateTimeKind.Utc);
        var rawEnd = request.EndDate < request.StartDate ? request.StartDate : request.EndDate;
        var endDate = DateTime.SpecifyKind(rawEnd, DateTimeKind.Utc);

        var creator = !string.IsNullOrWhiteSpace(request.CreatedBy)
            ? request.CreatedBy.Trim()
            : (!string.IsNullOrWhiteSpace(command.CurrentUser) ? command.CurrentUser : "Developer");

        var leave = new TeamLeave
        {
            TeamMemberId = request.TeamMemberId,
            StartDate = startDate,
            EndDate = endDate,
            Reason = string.IsNullOrWhiteSpace(request.Reason) ? "Planned Leave" : request.Reason.Trim(),
            LeaveType = ParseLeaveCategory(request.LeaveType),
            LeaveSlot = Enum.TryParse<LeaveSlotType>(request.LeaveSlot, true, out var slot) ? slot : LeaveSlotType.FullDay,
            Location = string.IsNullOrWhiteSpace(request.Location) ? "Offshore" : request.Location.Trim(),
            IsApproved = true,
            CreatedBy = creator,
            UpdatedBy = creator
        };

        dbContext.TeamLeaves.Add(leave);
        await dbContext.SaveChangesAsync(cancellationToken);

        var member = await dbContext.TeamMembers.FirstOrDefaultAsync(teamMember => teamMember.Id == request.TeamMemberId, cancellationToken);
        leave.TeamMember = member;

        return leave.ToDto(await dbContext.LoadHolidayCalendarAsync(cancellationToken));
    }

    public static LeaveCategory ParseLeaveCategory(string? input) => input?.Trim() switch
    {
        "Sick Leave" or "SickLeave" => LeaveCategory.SickLeave,
        "Comp Off" or "CompensatoryOff" => LeaveCategory.CompensatoryOff,
        "Offshore Public Holiday" or "PublicHoliday" => LeaveCategory.PublicHoliday,
        _ => LeaveCategory.PrivilegeLeave
    };
}

public record UpdateLeaveCommand(Guid Id, SubmitLeaveRequest Request, string? CurrentUser = null) : ICommand<Result<TeamLeaveDto>>;

public class UpdateLeaveCommandHandler(IAppDbContext dbContext) : ICommandHandler<UpdateLeaveCommand, Result<TeamLeaveDto>>
{
    public async Task<Result<TeamLeaveDto>> HandleAsync(UpdateLeaveCommand command, CancellationToken cancellationToken = default)
    {
        var leave = await dbContext.TeamLeaves.FindAsync([command.Id], cancellationToken);
        if (leave == null) return new Missing("Leave not found");

        var request = command.Request;
        var startDate = DateTime.SpecifyKind(request.StartDate, DateTimeKind.Utc);
        var rawEnd = request.EndDate < request.StartDate ? request.StartDate : request.EndDate;
        var endDate = DateTime.SpecifyKind(rawEnd, DateTimeKind.Utc);

        var updater = !string.IsNullOrWhiteSpace(request.CreatedBy)
            ? request.CreatedBy.Trim()
            : (!string.IsNullOrWhiteSpace(command.CurrentUser) ? command.CurrentUser : "Developer");

        leave.TeamMemberId = request.TeamMemberId;
        leave.StartDate = startDate;
        leave.EndDate = endDate;
        leave.Reason = string.IsNullOrWhiteSpace(request.Reason) ? "Planned Leave" : request.Reason.Trim();
        leave.LeaveType = SubmitLeaveCommandHandler.ParseLeaveCategory(request.LeaveType);
        leave.LeaveSlot = Enum.TryParse<LeaveSlotType>(request.LeaveSlot, true, out var slot) ? slot : LeaveSlotType.FullDay;
        if (!string.IsNullOrWhiteSpace(request.Location)) leave.Location = request.Location.Trim();
        leave.UpdatedBy = updater;

        await dbContext.SaveChangesAsync(cancellationToken);

        var member = await dbContext.TeamMembers.FirstOrDefaultAsync(existingMember => existingMember.Id == request.TeamMemberId, cancellationToken);
        leave.TeamMember = member;

        return leave.ToDto(await dbContext.LoadHolidayCalendarAsync(cancellationToken));
    }
}

public record DeleteLeaveCommand(Guid Id) : ICommand<bool>;

public class DeleteLeaveCommandHandler(IAppDbContext dbContext) : ICommandHandler<DeleteLeaveCommand, bool>
{
    public async Task<bool> HandleAsync(DeleteLeaveCommand command, CancellationToken cancellationToken = default)
    {
        var leave = await dbContext.TeamLeaves.FindAsync([command.Id], cancellationToken);
        if (leave == null) return false;

        dbContext.TeamLeaves.Remove(leave);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}
