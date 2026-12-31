namespace ScrumPulse.Tests.Controllers;

using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using ScrumPulse.Api.Controllers;
using ScrumPulse.Application.Common.Security;
using ScrumPulse.Application.DTOs;
using ScrumPulse.Application.Services;
using Xunit;

public class AiCoachControllerTests
{
    private static ClaimsPrincipal Session(string role) =>
        new(new ClaimsIdentity(
            [
                new Claim(ScrumPulseClaimTypes.TeamId, Guid.NewGuid().ToString()),
                new Claim(ScrumPulseClaimTypes.TeamRole, role)
            ],
            "Test"));

    [Theory]
    [InlineData("Developer", false)]
    [InlineData("ProductOwner", false)]
    [InlineData("ClientStakeholder", false)]
    [InlineData("ScrumMaster", true)]
    [InlineData("Cdl", true)]
    [InlineData("AgileCoach", true)]
    public async Task IndividualInsight_ThroughSuggest_RequiresAPrivilegedRole(string role, bool allowed)
    {
        var service = new RecordingAiService();
        var controller = new AiCoachController(service)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = Session(role) } }
        };

        var response = await controller.GenerateSuggestions(
            new GenerateAiSuggestionsRequest("Individual", TeamMemberId: Guid.NewGuid()),
            CancellationToken.None);

        var result = Assert.IsAssignableFrom<ObjectResult>(response.Result);
        Assert.Equal(allowed ? StatusCodes.Status200OK : StatusCodes.Status403Forbidden, result.StatusCode);
        Assert.Equal(allowed ? 1 : 0, service.IndividualCalls);
    }

    [Theory]
    [InlineData("Developer", false)]
    [InlineData("ScrumMaster", true)]
    public void IndividualInsight_ThroughGet_IsGuardedByAFilter(string role, bool allowed)
    {
        var filters = typeof(AiCoachController)
            .GetMethod(nameof(AiCoachController.GetIndividual))!
            .GetCustomAttributes(inherit: true)
            .OfType<IAuthorizationFilter>()
            .ToList();
        var context = new AuthorizationFilterContext(
            new ActionContext(new DefaultHttpContext { User = Session(role) }, new RouteData(), new ActionDescriptor()),
            []);

        Assert.Single(filters).OnAuthorization(context);

        Assert.Equal(allowed, context.Result is null);
    }

    [Fact]
    public async Task SquadInsight_StaysOpenToDevelopers()
    {
        var controller = new AiCoachController(new RecordingAiService())
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = Session("Developer") } }
        };

        var response = await controller.GenerateSuggestions(
            new GenerateAiSuggestionsRequest("Project", SprintId: Guid.NewGuid()),
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(response.Result);
    }

    private sealed class RecordingAiService : IAiAgentService
    {
        private static readonly AiSuggestionResponse Insight = new("L", "T", "S", [], [], "Low", DateTime.UtcNow);

        public int IndividualCalls { get; private set; }

        public Task<AiSuggestionResponse> GenerateIndividualCoachingAsync(Guid memberId, CancellationToken cancellationToken = default)
        {
            IndividualCalls++;
            return Task.FromResult(Insight);
        }

        public Task<AiSuggestionResponse> GenerateProjectSprintInsightsAsync(Guid sprintId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Insight);

        public Task<AiSuggestionResponse> GenerateCompanyStrategicInsightsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Insight);

        public Task<CopilotChatResponse> ProcessCopilotChatAsync(CopilotChatRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CopilotChatResponse("A", [], DateTime.UtcNow));
    }
}
