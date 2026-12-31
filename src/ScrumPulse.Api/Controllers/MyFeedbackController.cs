namespace ScrumPulse.Api.Controllers;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Application.Common.Security;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Mapping;

/// <summary>
/// The 1:1 records of the signed-in member. There is no member id to pass, so nobody can ask for a colleague's.
/// </summary>
[Route("api/my/feedback")]
public sealed class MyFeedbackController(IAppDbContext dbContext) : BaseApiController
{
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<MonthlyFeedbackDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IEnumerable<MonthlyFeedbackDto>>> GetMine(CancellationToken cancellationToken = default)
    {
        var member = User.GetTeamSession() is { } session ? await dbContext.FindSignedInMemberAsync(session, cancellationToken) : null;

        if (member is null)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Personal sign-in required",
                Detail = "Enter your personal sign-in code to see your 1:1 records."
            });
        }

        var records = await dbContext.Monthly1on1Feedbacks
            .Include(feedback => feedback.TeamMember)
            .Where(feedback => feedback.TeamMemberId == member.Id)
            .OrderByDescending(feedback => feedback.CreatedAtUtc)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return Ok(records.ToDtos());
    }
}
