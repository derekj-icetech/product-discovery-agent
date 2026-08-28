using JdtReportMcp;

namespace JdtReportMcp.Tests;

public class TrackedTicketsLoaderTests
{
    [Fact]
    public async Task LoadAsync_returns_keys_from_json_array_file()
    {
        var path = Path.GetTempFileName();
        await File.WriteAllTextAsync(path, "[\"JDT-1\", \"JDT-2\"]");

        try
        {
            var keys = await TrackedTicketsLoader.LoadAsync(path);

            Assert.Equal(["JDT-1", "JDT-2"], keys);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task LoadAsync_with_no_path_reads_ticketsjson_next_to_executable()
    {
        var defaultPath = Path.Combine(AppContext.BaseDirectory, "tickets.json");
        var existed = File.Exists(defaultPath);
        var original = existed ? await File.ReadAllTextAsync(defaultPath) : null;

        try
        {
            await File.WriteAllTextAsync(defaultPath, "[\"JDT-999\"]");

            var keys = await TrackedTicketsLoader.LoadAsync();

            Assert.Equal(["JDT-999"], keys);
        }
        finally
        {
            if (existed)
            {
                await File.WriteAllTextAsync(defaultPath, original!);
            }
            else
            {
                File.Delete(defaultPath);
            }
        }
    }

    [Fact]
    public async Task LoadAsync_reflects_edits_made_after_a_prior_call_not_a_cached_copy()
    {
        var path = Path.GetTempFileName();
        await File.WriteAllTextAsync(path, "[\"JDT-1\"]");

        try
        {
            var first = await TrackedTicketsLoader.LoadAsync(path);
            await File.WriteAllTextAsync(path, "[\"JDT-1\", \"JDT-2\"]");
            var second = await TrackedTicketsLoader.LoadAsync(path);

            Assert.Equal(["JDT-1"], first);
            Assert.Equal(["JDT-1", "JDT-2"], second);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
