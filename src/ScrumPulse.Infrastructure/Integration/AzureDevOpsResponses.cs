namespace ScrumPulse.Infrastructure.Integration;

using System.Text.Json;
using System.Text.Json.Serialization;

// The parts of the Azure DevOps answers that the import reads.

internal sealed class WiqlResponse
{
    [JsonPropertyName("workItems")]
    public List<WorkItemReference>? WorkItems { get; set; }
}

internal sealed class WorkItemReference
{
    [JsonPropertyName("id")]
    public int Id { get; set; }
}

internal sealed class WorkItemBatchResponse
{
    [JsonPropertyName("value")]
    public List<WorkItemFields>? Value { get; set; }
}

internal sealed class WorkItemFields
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("fields")]
    public Dictionary<string, JsonElement>? Fields { get; set; }
}

internal sealed class WorkItemUpdatesResponse
{
    [JsonPropertyName("value")]
    public List<WorkItemUpdate>? Value { get; set; }
}

internal sealed class WorkItemUpdate
{
    [JsonPropertyName("fields")]
    public Dictionary<string, FieldChange>? Fields { get; set; }

    [JsonPropertyName("revisedDate")]
    public DateTime? RevisedDate { get; set; }
}

internal sealed class FieldChange
{
    [JsonPropertyName("oldValue")]
    public object? OldValue { get; set; }

    [JsonPropertyName("newValue")]
    public object? NewValue { get; set; }
}

internal sealed class GitRepositoriesResponse
{
    [JsonPropertyName("value")]
    public List<GitRepositoryItem>? Value { get; set; }
}

internal sealed class GitRepositoryItem
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}

internal sealed class GitPullRequestsResponse
{
    [JsonPropertyName("value")]
    public List<GitPullRequestItem>? Value { get; set; }
}

internal sealed class GitPullRequestItem
{
    [JsonPropertyName("pullRequestId")]
    public int PullRequestId { get; set; }

    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("creationDate")]
    public DateTime CreationDate { get; set; }

    [JsonPropertyName("closedDate")]
    public DateTime? ClosedDate { get; set; }

    [JsonPropertyName("url")]
    public string? Url { get; set; }

    [JsonPropertyName("createdBy")]
    public GitIdentity? CreatedBy { get; set; }

    [JsonPropertyName("reviewers")]
    public List<GitReviewer>? Reviewers { get; set; }
}

internal sealed class GitIdentity
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; set; }

    [JsonPropertyName("uniqueName")]
    public string? UniqueName { get; set; }
}

internal sealed class GitReviewer
{
    [JsonPropertyName("id")]
    public string? Id { get; set; }

    [JsonPropertyName("displayName")]
    public string? DisplayName { get; set; }

    [JsonPropertyName("uniqueName")]
    public string? UniqueName { get; set; }

    [JsonPropertyName("vote")]
    public int Vote { get; set; }
}

internal sealed class GitThreadsResponse
{
    [JsonPropertyName("value")]
    public List<GitThreadItem>? Value { get; set; }
}

internal sealed class GitThreadItem
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("comments")]
    public List<GitCommentItem>? Comments { get; set; }
}

internal sealed class GitCommentItem
{
    [JsonPropertyName("id")]
    public int Id { get; set; }

    [JsonPropertyName("content")]
    public string? Content { get; set; }

    [JsonPropertyName("commentType")]
    public string? CommentType { get; set; }

    [JsonPropertyName("author")]
    public GitIdentity? Author { get; set; }
}

internal sealed class IterationNode
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("attributes")]
    public IterationAttributes? Attributes { get; set; }

    [JsonPropertyName("children")]
    public List<IterationNode>? Children { get; set; }
}

internal sealed class IterationAttributes
{
    [JsonPropertyName("startDate")]
    public DateTime? StartDate { get; set; }

    [JsonPropertyName("finishDate")]
    public DateTime? FinishDate { get; set; }
}
