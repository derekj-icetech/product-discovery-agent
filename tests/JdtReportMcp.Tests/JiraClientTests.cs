using System.Net.Http.Headers;
using System.Text;
using JdtReportMcp.Jira;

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
}
