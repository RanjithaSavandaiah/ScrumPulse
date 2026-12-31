namespace ScrumPulse.Tests.Domain;

using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Enums;
using Xunit;

public class WorkItemValidatorTests
{
    [Fact]
    public void Validate_WithValidTitle_ReturnsSuccess()
    {
        var problem = WorkItemValidator.ValidateTitle("Implement login page");

        Assert.Null(problem);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_WithEmptyTitle_ReturnsFailure(string? title)
    {
        var problem = WorkItemValidator.ValidateTitle(title);

        Assert.Equal(new Invalid("Work item title is mandatory"), problem);
    }

    [Fact]
    public void ValidateAcceptanceCriteria_ForTask_AlwaysSucceeds()
    {
        var problem = WorkItemValidator.ValidateAcceptanceCriteria(WorkItemType.TaskPbi, null);

        Assert.Null(problem);
    }

    [Fact]
    public void ValidateAcceptanceCriteria_ForBug_AlwaysSucceeds()
    {
        var problem = WorkItemValidator.ValidateAcceptanceCriteria(WorkItemType.Bug, "Some bug description");

        Assert.Null(problem);
    }

    [Fact]
    public void ValidateAcceptanceCriteria_ForUserStory_WithCriteria_Succeeds()
    {
        var description = "As a user I want to login\n**Acceptance Criteria (DoR):**\n- Given valid credentials, when I click login, then I should see the dashboard";
        var problem = WorkItemValidator.ValidateAcceptanceCriteria(WorkItemType.UserStory, description);

        Assert.Null(problem);
    }

    [Fact]
    public void ValidateAcceptanceCriteria_ForUserStory_WithoutCriteria_ReturnsFailure()
    {
        var problem = WorkItemValidator.ValidateAcceptanceCriteria(WorkItemType.UserStory, "Just a description without AC");

        Assert.Equal(new Invalid("Acceptance criteria is mandatory to add user story"), problem);
    }

    [Fact]
    public void ValidateAcceptanceCriteria_ForUserStory_WithEmptyMarker_ReturnsFailure()
    {
        var description = "Description\n**Acceptance Criteria (DoR):**\n   ";
        var problem = WorkItemValidator.ValidateAcceptanceCriteria(WorkItemType.UserStory, description);

        Assert.NotNull(problem);
    }

    [Fact]
    public void ValidateAcceptanceCriteria_ForUserStory_WithNullDescription_ReturnsFailure()
    {
        var problem = WorkItemValidator.ValidateAcceptanceCriteria(WorkItemType.UserStory, null);

        Assert.NotNull(problem);
    }

    [Fact]
    public void Validate_CombinesAllRules_ReturnsFirstFailure()
    {
        var problem = WorkItemValidator.Validate("", WorkItemType.UserStory, "No AC either");

        Assert.NotNull(problem);
        Assert.Contains("title", problem.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validate_WithValidTitleAndMissingAC_ReturnsACFailure()
    {
        var problem = WorkItemValidator.Validate("Valid Title", WorkItemType.UserStory, "No acceptance criteria");

        Assert.NotNull(problem);
        Assert.Contains("Acceptance criteria", problem.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validate_WithValidTaskAndNoAC_Succeeds()
    {
        var problem = WorkItemValidator.Validate("Fix login bug", WorkItemType.TaskPbi, "Just fix it");

        Assert.Null(problem);
    }

    [Fact]
    public void ValidateAcceptanceCriteria_CaseInsensitiveMarkerMatch()
    {
        var description = "Story\n**acceptance criteria (dor):**\n- criterion 1";
        var problem = WorkItemValidator.ValidateAcceptanceCriteria(WorkItemType.UserStory, description);

        Assert.Null(problem);
    }
}
