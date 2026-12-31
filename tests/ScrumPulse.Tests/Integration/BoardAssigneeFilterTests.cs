namespace ScrumPulse.Tests.Integration;

using ScrumPulse.Domain.Entities;
using ScrumPulse.Domain.Enums;
using Xunit;

public class BoardAssigneeFilterTests
{
    [Fact]
    public void NewConnection_FiltersToRosterMembers_ByDefault()
    {
        var connection = new BoardConnection();

        Assert.Equal(BoardAssigneeFilter.RosterMembersOnly, connection.AssigneeFilter);
    }

    [Fact]
    public void NewConnection_IsEnabledButHasNoCredential()
    {
        var connection = new BoardConnection();

        Assert.True(connection.IsEnabled);
        Assert.False(connection.HasStoredCredential);
    }

    [Fact]
    public void HasStoredCredential_ReportsPresenceWithoutExposingTheToken()
    {
        // The UI needs to show "connected" without the token ever reaching the browser.
        var connection = new BoardConnection { EncryptedCredential = "protected-payload" };

        Assert.True(connection.HasStoredCredential);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void HasStoredCredential_IsFalse_ForBlankValues(string? storedCredential)
    {
        var connection = new BoardConnection { EncryptedCredential = storedCredential };

        Assert.False(connection.HasStoredCredential);
    }

    [Fact]
    public void AreaPathFilter_IsOptIn()
    {
        var connection = new BoardConnection
        {
            AssigneeFilter = BoardAssigneeFilter.EveryoneInAreaPath,
            TeamOrAreaPath = @"Contoso\Offshore"
        };

        Assert.Equal(BoardAssigneeFilter.EveryoneInAreaPath, connection.AssigneeFilter);
        Assert.NotNull(connection.TeamOrAreaPath);
    }
}
