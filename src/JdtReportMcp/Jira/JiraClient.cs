using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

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

    public async Task<JiraIssueDto> GetIssueAsync(string key, CancellationToken cancellationToken = default)
    {
        var requestUri = $"rest/api/3/issue/{Uri.EscapeDataString(key)}"
            + "?fields=summary,description,status,priority,labels,votes,created,updated,issuelinks"
            + "&expand=renderedFields";

        var response = await _httpClient.GetAsync(requestUri, cancellationToken);

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonSerializer.DeserializeAsync<JiraIssueDto>(stream, cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException($"Jira returned an empty response body for {key}.");
    }
}
