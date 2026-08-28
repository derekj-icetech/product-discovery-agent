using System.Net.Http.Headers;
using System.Text;

namespace JdtReportMcp.Jira;

public sealed class JiraClient
{
    private readonly HttpClient _httpClient;

    public JiraClient(HttpClient httpClient, JiraOptions options)
    {
        _httpClient = httpClient;
        _httpClient.BaseAddress = new Uri(options.Site.TrimEnd('/') + "/");

        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{options.Email}:{options.ApiToken}"));
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", credentials);
    }
}
