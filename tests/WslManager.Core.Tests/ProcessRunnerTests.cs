using System.ComponentModel;
using WslManager.Core;

namespace WslManager.Core.Tests;

public sealed class ProcessRunnerTests : IDisposable
{
    private readonly string _script = Path.Combine(Path.GetTempPath(), $"wslmgr-{Guid.NewGuid():N}.ps1");
    private readonly ProcessRunner _runner = new();

    public void Dispose() => File.Delete(_script);

    private Task<ProcessResult> RunScript(string body, params string[] args)
    {
        File.WriteAllText(_script, body);
        return _runner.RunAsync("powershell.exe", ["-NoProfile", "-ExecutionPolicy", "Bypass", "-File", _script, .. args]);
    }

    [Fact]
    public async Task Nonzero_exit_code_is_returned_not_thrown()
    {
        var r = await _runner.RunAsync("cmd.exe", ["/c", "exit 3"]);
        Assert.Equal(3, r.ExitCode);
    }

    [Fact]
    public async Task Arguments_with_spaces_and_metacharacters_stay_single_arguments()
    {
        var r = await RunScript("param($a,$b) \"[$a][$b]\"", "a b", "c;d&e");
        Assert.Equal("[a b][c;d&e]", r.StdOut.Trim());
    }

    [Fact]
    public async Task Large_output_on_both_streams_does_not_deadlock()
    {
        var r = await RunScript("$l='x'*1023; 1..1024 | % { [Console]::Out.WriteLine($l); [Console]::Error.WriteLine($l) }")
            .WaitAsync(TimeSpan.FromSeconds(30));
        Assert.True(r.StdOut.Length >= 1024 * 1024);
        Assert.True(r.StdErr.Length >= 1024 * 1024);
    }

    [Fact]
    public async Task Sets_WSL_UTF8_for_child()
    {
        var r = await RunScript("$env:WSL_UTF8");
        Assert.Equal("1", r.StdOut.Trim());
    }

    [Fact]
    public async Task Missing_executable_throws_Win32Exception()
        => await Assert.ThrowsAsync<Win32Exception>(() => _runner.RunAsync("wslmgr-no-such.exe", []));
}