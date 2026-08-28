# Jira REST API v3 Client Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Implement `JiraClient`, the DTOs it deserializes into, and its error mapping, so `GetIssueAsync(key)` can fetch a single Jira issue's summary/status/priority/labels/votes/dates/links/rendered-description and never let a raw HTTP exception escape.

**Architecture:** A single `JiraModels.cs` file holds the raw DTOs matching Jira's actual JSON shape (so `System.Text.Json` deserializes with only `[JsonPropertyName]` attributes, no custom converters). `JiraClient` wraps an `HttpClient` injected via `IHttpClientFactory` (`AddHttpClient<JiraClient>()`), sets `BaseAddress` and a Basic-auth header once at construction from `JiraOptions`, and exposes `GetIssueAsync(key)`. Non-2xx responses and transport failures are caught inside `JiraClient` and rethrown as `JiraLookupException` — nothing above this layer ever sees a raw `HttpRequestException`.

**Tech Stack:** C# / .NET 9, `System.Text.Json` (already used by `TrackedTicketsLoader`, no new JSON package), `Microsoft.Extensions.Http` (new package, for `AddHttpClient`), xUnit, a hand-rolled `FakeHttpMessageHandler` test double (no mocking library is referenced in this repo).

**Spec:** Beads issue `product-discovery-agent-gzi.2` and its children `.2.1`–`.2.4` (`bd show product-discovery-agent-gzi.2`), plus the design field on the parent epic `product-discovery-agent-gzi`.

## Global Constraints

- Target framework: net9.0, `ImplicitUsings` and `Nullable` both enabled (match existing `JdtReportMcp.csproj`).
- No LLM calls inside the server — this client is pure data retrieval.
- Use `expand=renderedFields` and read `renderedFields.description` (HTML string) — never hand-parse the raw Atlassian Document Format `description` field.
- A stdio MCP server must never write to stdout except JSON-RPC messages — no `Console.WriteLine` anywhere in this code; logging (if any) goes through the existing `ILogger`/stderr setup.
- Non-2xx Jira responses (404/403/401 and others) and transport failures map to `JiraLookupException` with a short human-readable reason — never let `HttpRequestException` or an unhandled non-success status code escape `JiraClient`.
- Env vars (`JIRA_SITE`, `JIRA_EMAIL`, `JIRA_API_TOKEN`) are read via `JiraOptionsBinder`/`JiraOptions`, already implemented — do not re-implement config binding here.

---

### Task 1: JiraModels DTOs

**Files:**
- Create: `src/JdtReportMcp/Jira/JiraModels.cs`
- Test: `tests/JdtReportMcp.Tests/JiraModelsTests.cs`

**Interfaces:**
- Consumes: nothing new (plain DTOs).
- Produces (used by Tasks 3 and 4, and later by phase 3's tools):
  - `JiraIssueDto { string Key; JiraIssueFieldsDto Fields; JiraRenderedFieldsDto? RenderedFields; }`
  - `JiraIssueFieldsDto { string Summary; JiraStatusDto Status; JiraPriorityDto? Priority; string[] Labels; JiraVotesDto? Votes; string Created; string Updated; JiraIssueLinkDto[] IssueLinks; }`
  - `JiraRenderedFieldsDto { string? Description; }`
  - `JiraStatusDto { string Name; }`
  - `JiraPriorityDto { string Name; }`
  - `JiraVotesDto { int Votes; }`
  - `JiraIssueLinkDto { JiraIssueLinkTypeDto Type; JiraLinkedIssueDto? InwardIssue; JiraLinkedIssueDto? OutwardIssue; }`
  - `JiraIssueLinkTypeDto { string Name; string Inward; string Outward; }`
  - `JiraLinkedIssueDto { string Key; JiraLinkedIssueFieldsDto Fields; }`
  - `JiraLinkedIssueFieldsDto { string Summary; JiraStatusDto Status; }`

- [ ] **Step 1: Write the failing test**

Create `tests/JdtReportMcp.Tests/JiraModelsTests.cs`:

```csharp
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
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/JdtReportMcp.Tests --filter FullyQualifiedName~JiraModelsTests`
Expected: FAIL to compile — `JdtReportMcp.Jira.JiraIssueDto` (and friends) do not exist yet.

- [ ] **Step 3: Write minimal implementation**

Create `src/JdtReportMcp/Jira/JiraModels.cs`:

```csharp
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
```

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/JdtReportMcp.Tests --filter FullyQualifiedName~JiraModelsTests`
Expected: PASS (2 tests).

- [ ] **Step 5: Commit**

```bash
git add src/JdtReportMcp/Jira/JiraModels.cs tests/JdtReportMcp.Tests/JiraModelsTests.cs
git commit -m "feat: add JiraModels DTOs for issue REST API v3 shape"
```

---

### Task 2: JiraClient scaffold with Basic auth + DI registration

**Files:**
- Create: `src/JdtReportMcp/Jira/JiraClient.cs`
- Modify: `src/JdtReportMcp/JdtReportMcp.csproj` (add `Microsoft.Extensions.Http` package)
- Modify: `src/JdtReportMcp/Program.cs:13` (register `AddHttpClient<JiraClient>()` after the `JiraOptions` singleton registration)
- Test: `tests/JdtReportMcp.Tests/JiraClientTests.cs`

**Interfaces:**
- Consumes: `JiraOptions { string Site; string Email; string ApiToken; }` (existing, from `src/JdtReportMcp/Jira/JiraOptions.cs`).
- Produces (used by Task 3): `JiraClient(HttpClient httpClient, JiraOptions options)` constructor that leaves `httpClient.BaseAddress` and `httpClient.DefaultRequestHeaders.Authorization` set; no request methods yet.

- [ ] **Step 1: Write the failing test**

Create `tests/JdtReportMcp.Tests/JiraClientTests.cs`:

```csharp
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
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/JdtReportMcp.Tests --filter FullyQualifiedName~JiraClientTests`
Expected: FAIL to compile — `JdtReportMcp.Jira.JiraClient` does not exist yet.

- [ ] **Step 3: Write minimal implementation**

Create `src/JdtReportMcp/Jira/JiraClient.cs`:

```csharp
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
```

Add the package reference to `src/JdtReportMcp/JdtReportMcp.csproj` (inside the existing `<ItemGroup>` with the other `PackageReference`s, `:10-13`):

```xml
    <PackageReference Include="Microsoft.Extensions.Http" Version="10.0.11" />
```

Modify `src/JdtReportMcp/Program.cs` — add the `using` and the registration right after the `JiraOptions` singleton line (`:13`):

```csharp
using JdtReportMcp.Jira;
```

```csharp
builder.Services.AddSingleton(JiraOptionsBinder.Bind(builder.Configuration));
builder.Services.AddHttpClient<JiraClient>();
```

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/JdtReportMcp.Tests --filter FullyQualifiedName~JiraClientTests`
Expected: PASS (3 tests).

Then run the full suite once to confirm the new package/DI registration didn't break host startup (JiraOptions.Site is empty in the test environment, but `JiraClient` is never resolved from the container yet, so `StdioHostProcessTests` should still pass unchanged):

Run: `dotnet test tests/JdtReportMcp.Tests`
Expected: PASS (all tests, including `StdioHostProcessTests`).

- [ ] **Step 5: Commit**

```bash
git add src/JdtReportMcp/Jira/JiraClient.cs src/JdtReportMcp/JdtReportMcp.csproj src/JdtReportMcp/Program.cs tests/JdtReportMcp.Tests/JiraClientTests.cs
git commit -m "feat: add JiraClient with Basic-auth HttpClient setup and DI registration"
```

---

### Task 3: GetIssueAsync(key) happy path

**Files:**
- Create: `tests/JdtReportMcp.Tests/Testing/FakeHttpMessageHandler.cs`
- Modify: `src/JdtReportMcp/Jira/JiraClient.cs`
- Test: `tests/JdtReportMcp.Tests/JiraClientTests.cs` (add cases)

**Interfaces:**
- Consumes: `JiraIssueDto` (Task 1), `JiraClient` constructor (Task 2).
- Produces (used by Task 4): `Task<JiraIssueDto> JiraClient.GetIssueAsync(string key, CancellationToken cancellationToken = default)` — on a non-2xx response it currently lets an `HttpRequestException`-free but otherwise unhandled failure surface (Task 4 replaces the failure path with `JiraLookupException`); on success it returns the deserialized `JiraIssueDto`.

- [ ] **Step 1: Write the failing test**

Create `tests/JdtReportMcp.Tests/Testing/FakeHttpMessageHandler.cs`:

```csharp
namespace JdtReportMcp.Tests.Testing;

public sealed class FakeHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

    public FakeHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        _responder = responder;
    }

    public HttpRequestMessage? LastRequest { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        LastRequest = request;
        return Task.FromResult(_responder(request));
    }
}
```

Add to `tests/JdtReportMcp.Tests/JiraClientTests.cs` (add these `using`s at the top: `using System.Net;`, `using JdtReportMcp.Tests.Testing;`) and these two `[Fact]`s:

```csharp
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
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/JdtReportMcp.Tests --filter FullyQualifiedName~JiraClientTests`
Expected: FAIL to compile — `JiraClient.GetIssueAsync` does not exist yet.

- [ ] **Step 3: Write minimal implementation**

Modify `src/JdtReportMcp/Jira/JiraClient.cs` — add `using System.Text.Json;` at the top and this method inside the class:

```csharp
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
```

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/JdtReportMcp.Tests --filter FullyQualifiedName~JiraClientTests`
Expected: PASS (5 tests: the 3 from Task 2 plus these 2).

- [ ] **Step 5: Commit**

```bash
git add tests/JdtReportMcp.Tests/Testing/FakeHttpMessageHandler.cs src/JdtReportMcp/Jira/JiraClient.cs tests/JdtReportMcp.Tests/JiraClientTests.cs
git commit -m "feat: implement JiraClient.GetIssueAsync against real Jira fields"
```

---

### Task 4: Map non-2xx Jira responses to JiraLookupException

**Files:**
- Create: `src/JdtReportMcp/Jira/JiraLookupException.cs`
- Modify: `src/JdtReportMcp/Jira/JiraClient.cs`
- Test: `tests/JdtReportMcp.Tests/JiraClientTests.cs` (add cases)

**Interfaces:**
- Consumes: `JiraClient.GetIssueAsync` (Task 3).
- Produces (used by phase 3's MCP tools, per the epic's `.3` task): `JiraLookupException : Exception` with a short human-readable `Message` describing the failure (`"not found"`, `"forbidden"`, `"unauthorized — check JIRA_API_TOKEN"`, `"unexpected status {code}"`, or `"request failed: {reason}"`). `GetIssueAsync` never lets a raw `HttpRequestException` or an unhandled non-success status code escape.

- [ ] **Step 1: Write the failing test**

Add to `tests/JdtReportMcp.Tests/JiraClientTests.cs`:

```csharp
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
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/JdtReportMcp.Tests --filter FullyQualifiedName~JiraClientTests`
Expected: FAIL — `JiraLookupException` does not exist yet (compile error), and once it's stubbed in, the 404/403/401/500/transport-failure cases fail because `GetIssueAsync` doesn't check `response.IsSuccessStatusCode` yet and doesn't catch `HttpRequestException`.

- [ ] **Step 3: Write minimal implementation**

Create `src/JdtReportMcp/Jira/JiraLookupException.cs`:

```csharp
namespace JdtReportMcp.Jira;

public sealed class JiraLookupException : Exception
{
    public JiraLookupException(string reason)
        : base(reason)
    {
    }
}
```

Modify `src/JdtReportMcp/Jira/JiraClient.cs` — add `using System.Net;` at the top, and replace the body of `GetIssueAsync` with:

```csharp
    public async Task<JiraIssueDto> GetIssueAsync(string key, CancellationToken cancellationToken = default)
    {
        var requestUri = $"rest/api/3/issue/{Uri.EscapeDataString(key)}"
            + "?fields=summary,description,status,priority,labels,votes,created,updated,issuelinks"
            + "&expand=renderedFields";

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.GetAsync(requestUri, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            throw new JiraLookupException($"request failed: {ex.Message}");
        }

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
```

(Note: this also replaces the earlier `InvalidOperationException` from Task 3 with a `JiraLookupException`, since an empty body is exactly the kind of failure this task's contract says must never escape as a raw/unstructured exception.)

- [ ] **Step 4: Run test to verify it passes**

Run: `dotnet test tests/JdtReportMcp.Tests --filter FullyQualifiedName~JiraClientTests`
Expected: PASS (10 tests: the 5 from Tasks 2–3 plus these 5).

Then run the full suite to confirm nothing else regressed:

Run: `dotnet test tests/JdtReportMcp.Tests`
Expected: PASS (all tests).

- [ ] **Step 5: Commit**

```bash
git add src/JdtReportMcp/Jira/JiraLookupException.cs src/JdtReportMcp/Jira/JiraClient.cs tests/JdtReportMcp.Tests/JiraClientTests.cs
git commit -m "feat: map non-2xx Jira responses and transport failures to JiraLookupException"
```

---

## After all tasks

- Run `dotnet build` from the repo root to confirm the whole solution still compiles.
- Run `dotnet test` from the repo root to confirm the full suite (existing `JiraOptionsBinderTests`, `TrackedTicketsLoaderTests`, `StdioHostProcessTests`, plus the new `JiraModelsTests`/`JiraClientTests`) passes.
- Close beads `product-discovery-agent-gzi.2.1`, `.2.2`, `.2.3`, `.2.4`, and `product-discovery-agent-gzi.2` itself once all four tasks are committed and verified.
