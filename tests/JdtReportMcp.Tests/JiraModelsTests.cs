using System.Text.Json;
using JdtReportMcp.Jira;

namespace JdtReportMcp.Tests;

public class JiraModelsTests
{
    private const string SampleIssueJson = """
    {
      "key": "JDT-123",
      "fields": {
        "summary": "Add dark mode support",
        "status": { "name": "In Progress" },
        "priority": { "name": "Medium" },
        "labels": ["ux", "frontend"],
        "votes": { "votes": 4 },
        "created": "2026-01-15T09:30:00.000+0000",
        "updated": "2026-02-01T14:12:00.000+0000",
        "issuelinks": [
          {
            "type": { "name": "Implements", "inward": "is implemented by", "outward": "implements" },
            "outwardIssue": {
              "key": "JDT-456",
              "fields": { "summary": "Dark mode toggle in settings", "status": { "name": "Done" } }
            }
          }
        ]
      },
      "renderedFields": {
        "description": "<p>Users have requested a dark mode option.</p>"
      }
    }
    """;

    [Fact]
    public void JiraIssueDto_deserializes_all_fields_from_real_shaped_json()
    {
        var issue = JsonSerializer.Deserialize<JiraIssueDto>(SampleIssueJson);

        Assert.NotNull(issue);
        Assert.Equal("JDT-123", issue!.Key);
        Assert.Equal("Add dark mode support", issue.Fields.Summary);
        Assert.Equal("In Progress", issue.Fields.Status.Name);
        Assert.Equal("Medium", issue.Fields.Priority?.Name);
        Assert.Equal(["ux", "frontend"], issue.Fields.Labels);
        Assert.Equal(4, issue.Fields.Votes?.Votes);
        Assert.Equal("2026-01-15T09:30:00.000+0000", issue.Fields.Created);
        Assert.Equal("2026-02-01T14:12:00.000+0000", issue.Fields.Updated);
        Assert.Equal("<p>Users have requested a dark mode option.</p>", issue.RenderedFields?.Description);

        var link = Assert.Single(issue.Fields.IssueLinks);
        Assert.Equal("Implements", link.Type.Name);
        Assert.Equal("is implemented by", link.Type.Inward);
        Assert.Equal("implements", link.Type.Outward);
        Assert.Null(link.InwardIssue);
        Assert.NotNull(link.OutwardIssue);
        Assert.Equal("JDT-456", link.OutwardIssue!.Key);
        Assert.Equal("Dark mode toggle in settings", link.OutwardIssue.Fields.Summary);
        Assert.Equal("Done", link.OutwardIssue.Fields.Status.Name);
    }

    [Fact]
    public void JiraIssueFieldsDto_tolerates_missing_optional_fields()
    {
        const string json = """
        {
          "key": "JDT-1",
          "fields": {
            "summary": "Minimal issue",
            "status": { "name": "Open" },
            "labels": [],
            "created": "2026-01-01T00:00:00.000+0000",
            "updated": "2026-01-01T00:00:00.000+0000",
            "issuelinks": []
          }
        }
        """;

        var issue = JsonSerializer.Deserialize<JiraIssueDto>(json);

        Assert.NotNull(issue);
        Assert.Null(issue!.Fields.Priority);
        Assert.Null(issue.Fields.Votes);
        Assert.Empty(issue.Fields.IssueLinks);
        Assert.Null(issue.RenderedFields);
    }
}
