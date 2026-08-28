using System.Diagnostics;

namespace JdtReportMcp.Tests;

public class StdioHostProcessTests
{
    private static ProcessStartInfo BuildStartInfo()
    {
        var exeName = OperatingSystem.IsWindows() ? "JdtReportMcp.exe" : "JdtReportMcp";
        var exePath = Path.Combine(AppContext.BaseDirectory, exeName);

        return new ProcessStartInfo(exePath)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
    }

    private static async Task<(int ExitCode, string StdOut, string StdErr)> RunAndCloseStdinAsync()
    {
        using var process = Process.Start(BuildStartInfo())
            ?? throw new InvalidOperationException("Failed to start JdtReportMcp process.");

        process.StandardInput.Close();

        var stdOutTask = process.StandardOutput.ReadToEndAsync();
        var stdErrTask = process.StandardError.ReadToEndAsync();

        var exited = process.WaitForExit(TimeSpan.FromSeconds(10));
        if (!exited)
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("JdtReportMcp process did not exit within 10 seconds.");
        }

        var stdOut = await stdOutTask;
        var stdErr = await stdErrTask;

        return (process.ExitCode, stdOut, stdErr);
    }

    [Fact]
    public async Task Host_starts_and_shuts_down_cleanly_when_stdin_closes()
    {
        var (exitCode, _, _) = await RunAndCloseStdinAsync();

        Assert.Equal(0, exitCode);
    }

    [Fact]
    public async Task Host_never_writes_log_output_to_stdout()
    {
        var (_, stdOut, _) = await RunAndCloseStdinAsync();

        Assert.Equal(string.Empty, stdOut);
    }

    [Fact]
    public async Task Host_writes_startup_log_output_to_stderr()
    {
        var (_, _, stdErr) = await RunAndCloseStdinAsync();

        Assert.Contains("Application started", stdErr);
    }
}
