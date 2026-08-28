using JdtReportMcp.Jira;
using Microsoft.Extensions.Configuration;

namespace JdtReportMcp.Tests;

public class JiraOptionsBinderTests
{
    [Fact]
    public void Bind_reads_site_email_and_token_from_configuration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["JIRA_SITE"] = "https://example.atlassian.net",
                ["JIRA_EMAIL"] = "user@example.com",
                ["JIRA_API_TOKEN"] = "secret-token",
            })
            .Build();

        var options = JiraOptionsBinder.Bind(configuration);

        Assert.Equal("https://example.atlassian.net", options.Site);
        Assert.Equal("user@example.com", options.Email);
        Assert.Equal("secret-token", options.ApiToken);
    }

    [Fact]
    public void Bind_defaults_missing_values_to_empty_string()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>())
            .Build();

        var options = JiraOptionsBinder.Bind(configuration);

        Assert.Equal(string.Empty, options.Site);
        Assert.Equal(string.Empty, options.Email);
        Assert.Equal(string.Empty, options.ApiToken);
    }
}
