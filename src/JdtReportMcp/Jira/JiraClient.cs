using System.Net;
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

        try
        {
            using var response = await _httpClient.GetAsync(requestUri, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw response.StatusCode switch
                {
                    HttpStatusCode.NotFound => new JiraLookupException("not found"),
                    HttpStatusCode.Forbidden => new JiraLookupException("forbidden"),
                    HttpStatusCode.Unauthorized => new JiraLookupException("unauthorized — check JIRA_API_TOKEN"),
                    _ => new JiraLookupException($"unexpected status {(int)response.StatusCode}"),
                };
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            return await JsonSerializer.DeserializeAsync<JiraIssueDto>(stream, cancellationToken: cancellationToken)
                ?? throw new JiraLookupException($"empty response body for {key}");
        }
        catch (HttpRequestException ex)
        {
            throw new JiraLookupException($"request failed: {ex.Message}", ex);
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new JiraLookupException($"request timed out after {_httpClient.Timeout.TotalSeconds:0}s", ex);
        }
        catch (JsonException ex)
        {
            throw new JiraLookupException($"invalid response body for {key}: {ex.Message}", ex);
        }
    }
}
