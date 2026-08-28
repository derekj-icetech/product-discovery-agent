using System.Net;
using System.Net.Http.Headers;
using System.Text;
using JdtReportMcp.Jira;
using JdtReportMcp.Tests.Testing;

namespace JdtReportMcp.Tests;

public class JiraClientTests
{
    [Fact]
    public void Constructor_sets_base_address_from_options_site()
    {
        var httpClient = new HttpClient();
        var options = new JiraOptions
        {
            Site = "https://example.atlassian.net",
            Email = "user@example.com",
            ApiToken = "secret-token",
        };

        _ = new JiraClient(httpClient, options);

        Assert.Equal("https://example.atlassian.net/", httpClient.BaseAddress!.ToString());
    }

    [Fact]
    public void Constructor_sets_basic_auth_header_from_email_and_token()
    {
        var httpClient = new HttpClient();
        var options = new JiraOptions
        {
            Site = "https://example.atlassian.net",
            Email = "user@example.com",
            ApiToken = "secret-token",
        };

        _ = new JiraClient(httpClient, options);

        var expectedCredentials = Convert.ToBase64String(Encoding.UTF8.GetBytes("user@example.com:secret-token"));
        var authHeader = httpClient.DefaultRequestHeaders.Authorization;
        Assert.NotNull(authHeader);
        Assert.Equal("Basic", authHeader!.Scheme);
        Assert.Equal(expectedCredentials, authHeader.Parameter);
    }

    [Fact]
    public void Constructor_tolerates_a_trailing_slash_on_site()
    {
        var httpClient = new HttpClient();
        var options = new JiraOptions
        {
            Site = "https://example.atlassian.net/",
            Email = "user@example.com",
            ApiToken = "secret-token",
        };

        _ = new JiraClient(httpClient, options);

        Assert.Equal("https://example.atlassian.net/", httpClient.BaseAddress!.ToString());
    }

    [Fact]
    public async Task GetIssueAsync_deserializes_issue_from_a_successful_response()
    {
        const string json = """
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
            "issuelinks": []
          },
          "renderedFields": {
            "description": "<p>Users have requested a dark mode option.</p>"
          }
        }
        """;
        var handler = new FakeHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        });
        var httpClient = new HttpClient(handler);
        var client = new JiraClient(httpClient, new JiraOptions
        {
            Site = "https://example.atlassian.net",
            Email = "user@example.com",
            ApiToken = "secret-token",
        });

        var issue = await client.GetIssueAsync("JDT-123");

        Assert.Equal("JDT-123", issue.Key);
        Assert.Equal("Add dark mode support", issue.Fields.Summary);
        Assert.Equal("In Progress", issue.Fields.Status.Name);
        Assert.Equal("<p>Users have requested a dark mode option.</p>", issue.RenderedFields?.Description);
    }

    [Fact]
    public async Task GetIssueAsync_requests_the_expected_path_and_query_string()
    {
        const string json = """
        {"key":"JDT-1","fields":{"summary":"x","status":{"name":"Open"},"labels":[],"created":"","updated":"","issuelinks":[]}}
        """;
        var handler = new FakeHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        });
        var httpClient = new HttpClient(handler);
        var client = new JiraClient(httpClient, new JiraOptions
        {
            Site = "https://example.atlassian.net",
            Email = "user@example.com",
            ApiToken = "secret-token",
        });

        await client.GetIssueAsync("JDT-1");

        Assert.NotNull(handler.LastRequest);
        Assert.Equal(HttpMethod.Get, handler.LastRequest!.Method);
        Assert.Equal("/rest/api/3/issue/JDT-1", handler.LastRequest.RequestUri!.AbsolutePath);
        Assert.Equal(
            "?fields=summary,description,status,priority,labels,votes,created,updated,issuelinks&expand=renderedFields",
            handler.LastRequest.RequestUri.Query);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "not found")]
    [InlineData(HttpStatusCode.Forbidden, "forbidden")]
    [InlineData(HttpStatusCode.Unauthorized, "unauthorized — check JIRA_API_TOKEN")]
    [InlineData(HttpStatusCode.InternalServerError, "unexpected status 500")]
    public async Task GetIssueAsync_maps_non_success_status_codes_to_JiraLookupException(HttpStatusCode statusCode, string expectedReason)
    {
        var handler = new FakeHttpMessageHandler(_ => new HttpResponseMessage(statusCode));
        var httpClient = new HttpClient(handler);
        var client = new JiraClient(httpClient, new JiraOptions
        {
            Site = "https://example.atlassian.net",
            Email = "user@example.com",
            ApiToken = "secret-token",
        });

        var exception = await Assert.ThrowsAsync<JiraLookupException>(() => client.GetIssueAsync("JDT-1"));

        Assert.Equal(expectedReason, exception.Message);
    }

    [Fact]
    public async Task GetIssueAsync_wraps_transport_failures_in_JiraLookupException()
    {
        var handler = new FakeHttpMessageHandler(_ => throw new HttpRequestException("connection refused"));
        var httpClient = new HttpClient(handler);
        var client = new JiraClient(httpClient, new JiraOptions
        {
            Site = "https://example.atlassian.net",
            Email = "user@example.com",
            ApiToken = "secret-token",
        });

        var exception = await Assert.ThrowsAsync<JiraLookupException>(() => client.GetIssueAsync("JDT-1"));

        Assert.Equal("request failed: connection refused", exception.Message);
    }

    [Fact]
    public async Task GetIssueAsync_wraps_a_client_side_timeout_in_JiraLookupException()
    {
        var handler = new FakeHttpMessageHandler(_ => throw new TaskCanceledException("timed out", new TimeoutException()));
        var httpClient = new HttpClient(handler);
        var client = new JiraClient(httpClient, new JiraOptions
        {
            Site = "https://example.atlassian.net",
            Email = "user@example.com",
            ApiToken = "secret-token",
        });

        var exception = await Assert.ThrowsAsync<JiraLookupException>(() => client.GetIssueAsync("JDT-1"));

        Assert.Contains("timed out", exception.Message);
    }

    [Fact]
    public async Task GetIssueAsync_wraps_a_non_json_response_body_in_JiraLookupException()
    {
        var handler = new FakeHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("<html>not json</html>", Encoding.UTF8, "text/html"),
        });
        var httpClient = new HttpClient(handler);
        var client = new JiraClient(httpClient, new JiraOptions
        {
            Site = "https://example.atlassian.net",
            Email = "user@example.com",
            ApiToken = "secret-token",
        });

        var exception = await Assert.ThrowsAsync<JiraLookupException>(() => client.GetIssueAsync("JDT-1"));

        Assert.Contains("invalid response body", exception.Message);
    }
}
