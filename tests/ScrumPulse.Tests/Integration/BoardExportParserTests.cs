namespace ScrumPulse.Tests.Integration;

using ScrumPulse.Application.Integration;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Enums;
using Xunit;

public class BoardExportParserTests
{
    private static BoardStateMapping DefaultMapping() => BoardStateMapping.FromJson(null);

    private static BoardExportParseResult Parse(
        string csvContent,
        ContentSensitivityPolicy contentPolicy = ContentSensitivityPolicy.RedactedTitles) =>
        BoardExportParser.Parse(csvContent, DefaultMapping(), contentPolicy);

    [Fact]
    public void Parse_KeepsColumnsAligned_WhenAQuotedFieldContainsACommma()
    {
        var result = Parse(
            """
            ID,Title,State,Story Points
            4182,"Fix totals for Contoso, Fabrikam and Northwind",Active,5
            """);

        var item = Assert.Single(result.Items);
        Assert.Equal("Fix totals for Contoso, Fabrikam and Northwind", item.Title);
        Assert.Equal(WorkItemStatus.InProgress, item.Status);
        Assert.Equal(5, item.StoryPoints);
    }

    [Fact]
    public void Parse_ReadsTheParentAndTheEstimate()
    {
        var result = Parse(
            """
            ID,Title,State,Parent,Original Estimate
            4182,Build the form,Active,4100,6.5
            4183,Test the form,Active,,
            """);

        Assert.Equal([("AB#4100", 6.5), (null, null)], result.Items.Select(item => (item.ParentKey, item.EstimatedHours)));
        Assert.Equal(TitleFingerprint.Of("AB#4100", "build  the FORM"), result.Items[0].TitleFingerprint);
        Assert.NotEqual(result.Items[0].TitleFingerprint, result.Items[1].TitleFingerprint);
    }

    [Fact]
    public void Parse_TreatsANewlineInsideQuotesAsPartOfTheField()
    {
        var result = Parse(
            "ID,Title,State\n" +
            "4182,\"Checkout fails\nwhen the basket is empty\",Active\n" +
            "4183,Second item,Closed\n");

        Assert.Equal(2, result.Items.Count);
        Assert.Equal("4182", result.Items[0].ExternalId);
        Assert.Equal("4183", result.Items[1].ExternalId);
        Assert.Equal(WorkItemStatus.Done, result.Items[1].Status);
    }

    [Fact]
    public void Parse_ReadsADoubledQuoteAsASingleCharacter()
    {
        var result = Parse(
            """
            ID,Title,State
            4182,"The ""Apply"" button does nothing",Active
            """);

        var item = Assert.Single(result.Items);
        Assert.Equal("The \"Apply\" button does nothing", item.Title);
    }

    [Fact]
    public void Parse_FindsTheIdColumn_DespiteAByteOrderMark()
    {
        var result = Parse("﻿ID,Title,State\n4182,Totals,Active\n");

        Assert.Single(result.Items);
        Assert.Equal("4182", result.Items[0].ExternalId);
    }

    [Fact]
    public void Parse_ReturnsNothingAndExplainsWhy_WhenThereIsNoIdColumn()
    {
        var result = Parse("Title,State\nTotals,Active\n");

        Assert.Empty(result.Items);
        Assert.Contains(result.Warnings, warning => warning.Contains("ID column", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Parse_MatchesHeadersCaseInsensitivelyAndUnderAlternativeNames()
    {
        var result = Parse(
            """
            work item id,TITLE,State,Assigned To,Iteration Path,Effort
            4182,Totals,Active,Priya Raman,Contoso\Sprint 12,8
            """);

        var item = Assert.Single(result.Items);
        Assert.Equal("4182", item.ExternalId);
        Assert.Equal("Totals", item.Title);
        Assert.Equal("Priya Raman", item.AssignedToDisplayName);
        Assert.Equal(@"Contoso\Sprint 12", item.IterationPath);
        Assert.Equal(8, item.StoryPoints);
    }

    [Fact]
    public void Parse_ImportsARepeatedWorkItemOnlyOnce()
    {
        var result = Parse(
            """
            ID,Title,State,Story Points
            4182,Parent epic,Active,8
            4183,First child,Active,3
            4182,Parent epic,Active,8
            4184,Second child,Active,2
            """);

        Assert.Equal(3, result.Items.Count);
        Assert.Equal(13, result.Items.Sum(item => item.StoryPoints));
    }

    [Fact]
    public void Parse_SkipsBlankTrailingRowsWithoutComplaining()
    {
        var result = Parse("ID,Title,State\n4182,Totals,Active\n\n,,\n");

        Assert.Single(result.Items);
        Assert.DoesNotContain(result.Warnings, warning => warning.Contains("had no work item ID", StringComparison.Ordinal));
    }

    [Fact]
    public void Parse_WarnsAboutARowThatCarriedContentButNoId()
    {
        var result = Parse("ID,Title,State\n4182,Totals,Active\n,Orphaned row,Active\n");

        Assert.Single(result.Items);
        Assert.Contains(result.Warnings, warning => warning.Contains("no work item ID", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Parse_ReducesAnExportedIdentityToItsDisplayName()
    {
        var result = Parse(
            """
            ID,Title,State,Assigned To
            4182,Totals,Active,Priya Raman <priya.raman@contoso.com>
            """);

        var item = Assert.Single(result.Items);
        Assert.Equal("Priya Raman", item.AssignedToDisplayName);
        Assert.DoesNotContain("@", item.AssignedToDisplayName!, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("1", PriorityLevel.Critical)]
    [InlineData("2", PriorityLevel.High)]
    [InlineData("3", PriorityLevel.Medium)]
    [InlineData("4", PriorityLevel.Low)]
    public void Parse_InvertsTheAzureDevOpsPriorityScale(string exportedPriority, PriorityLevel expected)
    {
        // In Azure DevOps 1 is the most urgent.
        var result = Parse($"ID,Title,State,Priority\n4182,Totals,Active,{exportedPriority}\n");

        Assert.Equal(expected, Assert.Single(result.Items).Priority);
    }

    [Fact]
    public void Parse_ReadsStoryPointsExportedAsADecimal()
    {
        // The field is a double on the board and exports as "5.0" even when whole.
        var result = Parse("ID,Title,State,Story Points\n4182,Totals,Active,5.0\n");

        Assert.Equal(5, Assert.Single(result.Items).StoryPoints);
    }

    [Fact]
    public void Parse_ReadsAnUnestimatedItemAsZeroRatherThanADefault()
    {
        var result = Parse("ID,Title,State,Story Points\n4182,Totals,Active,\n");

        Assert.Equal(0, Assert.Single(result.Items).StoryPoints);
    }

    [Fact]
    public void Parse_ReadsExportedDatesAsUtc()
    {
        // The format depends on who downloaded the file.
        var result = Parse(
            """
            ID,Title,State,Created Date,Activated Date,Closed Date
            4182,Totals,Closed,2026-09-14T08:30:00Z,2026-09-15T09:00:00Z,2026-09-20T17:00:00Z
            """);

        var item = Assert.Single(result.Items);
        Assert.Equal(new DateTime(2026, 9, 14, 8, 30, 0, DateTimeKind.Utc), item.CreatedAtUtc);
        Assert.Equal(new DateTime(2026, 9, 15, 9, 0, 0, DateTimeKind.Utc), item.Timeline.PickedUpAtUtc);
        Assert.Equal(new DateTime(2026, 9, 20, 17, 0, 0, DateTimeKind.Utc), item.Timeline.CompletedAtUtc);
        Assert.Equal(DateTimeKind.Utc, item.CreatedAtUtc.Kind);
    }

    [Fact]
    public void Parse_UnderMetricsOnly_UsesTheReferenceAndNeverTheExportedTitle()
    {
        var result = Parse(
            "ID,Title,State\n4182,Contoso renewal blocked by billing,Active\n",
            ContentSensitivityPolicy.MetricsOnly);

        var item = Assert.Single(result.Items);
        Assert.Equal("AB#4182", item.Title);
        Assert.DoesNotContain("Contoso", item.Title, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(ContentSensitivityPolicy.MetricsOnly)]
    [InlineData(ContentSensitivityPolicy.RedactedTitles)]
    [InlineData(ContentSensitivityPolicy.RedactedTitlesAndDescriptions)]
    public void Parse_NeverReadsADescriptionFromAnExport(ContentSensitivityPolicy contentPolicy)
    {
        var result = Parse(
            """
            ID,Title,State,Description
            4182,Totals,Active,"Customer ACME reported this; see https://internal/screenshot.png"
            """,
            contentPolicy);

        Assert.Equal(string.Empty, Assert.Single(result.Items).Description);
    }

    [Fact]
    public void Parse_NeverConstructsAnExternalUrl()
    {
        var result = Parse("ID,Title,State\n4182,Totals,Active\n");

        Assert.Null(Assert.Single(result.Items).ExternalUrl);
    }

    [Fact]
    public void Parse_AlwaysStatesThatStageTimestampsCouldNotBeDerived()
    {
        var result = Parse("ID,Title,State\n4182,Totals,Active\n");

        Assert.Contains(
            result.Warnings,
            warning => warning.Contains("no history", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Parse_NamesTheBoardStatesNoMappingCovered()
    {
        var result = Parse(
            """
            ID,Title,State
            4182,Totals,Awaiting Client Sign-off
            4183,Shipping,Active
            """);

        Assert.Contains(
            result.Warnings,
            warning => warning.Contains("Awaiting Client Sign-off", StringComparison.Ordinal));

        Assert.Equal(WorkItemStatus.Backlog, result.Items[0].Status);
    }

    [Fact]
    public void Parse_ReportsAnEmptyFileRatherThanSucceedingSilently()
    {
        var result = Parse("   ");

        Assert.Empty(result.Items);
        Assert.NotEmpty(result.Warnings);
    }

    [Fact]
    public void Parse_ReportsHeaderOnlyFileAsContainingNoRows()
    {
        var result = Parse("ID,Title,State\n");

        Assert.Empty(result.Items);
        Assert.Contains(result.Warnings, warning => warning.Contains("contained no rows"));
    }
}
