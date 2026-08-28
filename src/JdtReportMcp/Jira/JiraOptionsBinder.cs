using Microsoft.Extensions.Configuration;

namespace JdtReportMcp.Jira;

public static class JiraOptionsBinder
{
    public static JiraOptions Bind(IConfiguration configuration)
    {
        return new JiraOptions
        {
            Site = configuration["JIRA_SITE"] ?? string.Empty,
            Email = configuration["JIRA_EMAIL"] ?? string.Empty,
            ApiToken = configuration["JIRA_API_TOKEN"] ?? string.Empty,
        };
    }
}
