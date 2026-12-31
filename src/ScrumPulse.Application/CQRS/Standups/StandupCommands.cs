namespace ScrumPulse.Application.CQRS.Standups;

using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Mapping;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Entities;

public record GetStandupsQuery(Guid? SprintId = null, Guid? MemberId = null, DateTime? Date = null)
    : IQuery<IEnumerable<DailyStandupDto>>;

public class GetStandupsQueryHandler(IAppDbContext dbContext) : IQueryHandler<GetStandupsQuery, IEnumerable<DailyStandupDto>>
{
    public async Task<IEnumerable<DailyStandupDto>> HandleAsync(GetStandupsQuery query, CancellationToken cancellationToken = default)
    {
        var dbQuery = dbContext.DailyStandups
            .Include(standup => standup.TeamMember)
            .AsQueryable();

        if (query.SprintId.HasValue) dbQuery = dbQuery.Where(standup => standup.SprintId == query.SprintId.Value);
        if (query.MemberId.HasValue) dbQuery = dbQuery.Where(standup => standup.TeamMemberId == query.MemberId.Value);
        if (query.Date.HasValue)
        {
            var targetDate = query.Date.Value.Date;
            dbQuery = dbQuery.Where(standup => standup.StandupDate.Date == targetDate);
        }

        var list = await dbQuery
            .OrderByDescending(standup => standup.StandupDate)
            .ThenByDescending(standup => standup.CreatedAtUtc)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return list.ToDtos();
    }
}

public record SubmitStandupCommand(SubmitStandupRequest Request) : ICommand<Result<DailyStandupDto>>;

public class SubmitStandupCommandHandler(IAppDbContext dbContext) : ICommandHandler<SubmitStandupCommand, Result<DailyStandupDto>>
{
    public async Task<Result<DailyStandupDto>> HandleAsync(SubmitStandupCommand command, CancellationToken cancellationToken = default)
    {
        var request = command.Request;
        if (request.TeamMemberId == Guid.Empty)
        {
            return new Invalid("Please select a team member");
        }

        if (string.IsNullOrWhiteSpace(request.YesterdaySummary))
        {
            return new Invalid("Yesterday summary is mandatory");
        }

        if (string.IsNullOrWhiteSpace(request.TodayPlan))
        {
            return new Invalid("Today plan is mandatory");
        }

        var standup = new DailyStandup
        {
            TeamMemberId = request.TeamMemberId,
            SprintId = request.SprintId,
            YesterdaySummary = request.YesterdaySummary,
            TodayPlan = request.TodayPlan,
            BlockersText = request.BlockersText ?? "None",
            MoodScore = request.MoodScore,
            StandupDate = DateTime.UtcNow
        };

        dbContext.DailyStandups.Add(standup);
        await dbContext.SaveChangesAsync(cancellationToken);

        var member = await dbContext.TeamMembers.FirstOrDefaultAsync(teamMember => teamMember.Id == request.TeamMemberId, cancellationToken);
        standup.TeamMember = member;

        return standup.ToDto();
    }
}

public record UpdateStandupCommand(Guid Id, SubmitStandupRequest Request) : ICommand<Result<DailyStandupDto>>;

public class UpdateStandupCommandHandler(IAppDbContext dbContext) : ICommandHandler<UpdateStandupCommand, Result<DailyStandupDto>>
{
    public async Task<Result<DailyStandupDto>> HandleAsync(UpdateStandupCommand command, CancellationToken cancellationToken = default)
    {
        var request = command.Request;
        if (request.TeamMemberId == Guid.Empty)
        {
            return new Invalid("Please select a team member");
        }

        if (string.IsNullOrWhiteSpace(request.YesterdaySummary))
        {
            return new Invalid("Yesterday summary is mandatory");
        }

        if (string.IsNullOrWhiteSpace(request.TodayPlan))
        {
            return new Invalid("Today plan is mandatory");
        }

        var standup = await dbContext.DailyStandups.FindAsync([command.Id], cancellationToken);
        if (standup == null) return new Missing("Standup not found");

        standup.TeamMemberId = request.TeamMemberId;
        if (request.SprintId.HasValue) standup.SprintId = request.SprintId;
        standup.YesterdaySummary = request.YesterdaySummary;
        standup.TodayPlan = request.TodayPlan;
        standup.BlockersText = request.BlockersText ?? "None";
        standup.MoodScore = request.MoodScore;

        await dbContext.SaveChangesAsync(cancellationToken);

        var member = await dbContext.TeamMembers.FirstOrDefaultAsync(existingMember => existingMember.Id == request.TeamMemberId, cancellationToken);
        standup.TeamMember = member;

        return standup.ToDto();
    }
}

public record DeleteStandupCommand(Guid Id) : ICommand<bool>;

public class DeleteStandupCommandHandler(IAppDbContext dbContext) : ICommandHandler<DeleteStandupCommand, bool>
{
    public async Task<bool> HandleAsync(DeleteStandupCommand command, CancellationToken cancellationToken = default)
    {
        var item = await dbContext.DailyStandups.FindAsync([command.Id], cancellationToken);
        if (item == null) return false;

        dbContext.DailyStandups.Remove(item);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public record ClearAllStandupsCommand : ICommand<int>;

public class ClearAllStandupsCommandHandler(IAppDbContext dbContext) : ICommandHandler<ClearAllStandupsCommand, int>
{
    public async Task<int> HandleAsync(ClearAllStandupsCommand command, CancellationToken cancellationToken = default)
    {
        return await dbContext.DailyStandups.ExecuteDeleteAsync(cancellationToken);
    }
}
