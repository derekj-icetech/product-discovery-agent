using System.Text.Json;

namespace JdtReportMcp;

public static class TrackedTicketsLoader
{
    public static async Task<IReadOnlyList<string>> LoadAsync(string? path = null, CancellationToken cancellationToken = default)
    {
        path ??= Path.Combine(AppContext.BaseDirectory, "tickets.json");

        await using var stream = File.OpenRead(path);
        var keys = await JsonSerializer.DeserializeAsync<string[]>(stream, cancellationToken: cancellationToken);

        return keys ?? [];
    }
}
