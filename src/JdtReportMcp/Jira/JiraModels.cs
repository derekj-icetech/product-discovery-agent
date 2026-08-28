using System.Text.Json.Serialization;

namespace JdtReportMcp.Jira;

public sealed class JiraIssueDto
{
    [JsonPropertyName("key")]
    public string Key { get; set; } = string.Empty;

    [JsonPropertyName("fields")]
    public JiraIssueFieldsDto Fields { get; set; } = new();

    [JsonPropertyName("renderedFields")]
    public JiraRenderedFieldsDto? RenderedFields { get; set; }
}

public sealed class JiraIssueFieldsDto
{
    [JsonPropertyName("summary")]
    public string Summary { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public JiraStatusDto Status { get; set; } = new();

    [JsonPropertyName("priority")]
    public JiraPriorityDto? Priority { get; set; }

    [JsonPropertyName("labels")]
    public string[] Labels { get; set; } = [];

    [JsonPropertyName("votes")]
    public JiraVotesDto? Votes { get; set; }

    [JsonPropertyName("created")]
    public string Created { get; set; } = string.Empty;

    [JsonPropertyName("updated")]
    public string Updated { get; set; } = string.Empty;

    [JsonPropertyName("issuelinks")]
    public JiraIssueLinkDto[] IssueLinks { get; set; } = [];
}

public sealed class JiraRenderedFieldsDto
{
    [JsonPropertyName("description")]
    public string? Description { get; set; }
}

public sealed class JiraStatusDto
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}

public sealed class JiraPriorityDto
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;
}

public sealed class JiraVotesDto
{
    [JsonPropertyName("votes")]
    public int Votes { get; set; }
}

public sealed class JiraIssueLinkDto
{
    [JsonPropertyName("type")]
    public JiraIssueLinkTypeDto Type { get; set; } = new();

    [JsonPropertyName("inwardIssue")]
    public JiraLinkedIssueDto? InwardIssue { get; set; }

    [JsonPropertyName("outwardIssue")]
    public JiraLinkedIssueDto? OutwardIssue { get; set; }
}

public sealed class JiraIssueLinkTypeDto
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("inward")]
    public string Inward { get; set; } = string.Empty;

    [JsonPropertyName("outward")]
    public string Outward { get; set; } = string.Empty;
}

public sealed class JiraLinkedIssueDto
{
    [JsonPropertyName("key")]
    public string Key { get; set; } = string.Empty;

    [JsonPropertyName("fields")]
    public JiraLinkedIssueFieldsDto Fields { get; set; } = new();
}

public sealed class JiraLinkedIssueFieldsDto
{
    [JsonPropertyName("summary")]
    public string Summary { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public JiraStatusDto Status { get; set; } = new();
}
