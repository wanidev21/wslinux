using WslManager.Core;

namespace WslManager.Core.Tests;

public sealed class WslServiceMutationTests : IDisposable
{
    private sealed class Registry(params Distro[] distros) : IDistroRegistry
    {
        public IReadOnlyList<Distro> Read() => distros;
    }

    private static readonly Distro Source = new(Guid.NewGuid(), "src", 2, false, false, "", 10);
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"wslmgr-{Guid.NewGuid():N}");
    private readonly FakeProcessRunner _runner = new();

    public WslServiceMutationTests() => Directory.CreateDirectory(_root);
    public void Dispose() => Directory.Delete(_root, recursive: true);

    private string Backups => Path.Combine(_root, "backups");
    private WslService Service(long free = long.MaxValue) => new(_runner, new Registry(Source), _ => free, _root);
    private void ExportWrites(string content) => _runner.On("--export", effect: a => File.WriteAllText(a[2], content));
    private string[] Verbs() => _runner.Runs.Select(r => r.Args.First(a => a is "id" or "--terminate" or "--export" or "--import" or "--manage" or "--unregister" or "--install")).ToArray();

    [Fact]
    public async Task Install_passes_name_and_does_not_launch()
    {
        await Service().InstallAsync("Ubuntu", "new");
        Assert.Equal(["--install", "Ubuntu", "--name", "new", "--no-launch"], _runner.Runs.Single().Args);
    }

    [Theory]
    [InlineData("a.tar", false)]
    [InlineData("a.tar.gz", false)]
    [InlineData("A.VHDX", true)]
    public async Task Import_adds_vhd_only_for_vhdx(string file, bool vhd)
    {
        await Service().ImportAsync("new", file);
        string[] expected = ["--import", "new", Path.Combine(_root, "new"), file];
        Assert.Equal(vhd ? [.. expected, "--vhd"] : expected, _runner.Runs.Single().Args);
    }

    [Fact]
    public async Task Import_refuses_nonempty_folder()
    {
        Directory.CreateDirectory(Path.Combine(_root, "new"));
        File.WriteAllText(Path.Combine(_root, "new", "keep"), "x");
        await Assert.ThrowsAsync<WslException>(() => Service().ImportAsync("new", "a.tar"));
        Assert.Empty(_runner.Runs);
        Assert.True(File.Exists(Path.Combine(_root, "new", "keep")));
    }

    [Fact]
    public async Task Failed_import_removes_the_empty_folder_it_created()
    {
        _runner.On("--import", 1);
        await Assert.ThrowsAsync<WslException>(() => Service().ImportAsync("new", "a.tar"));
        Assert.False(Directory.Exists(Path.Combine(_root, "new")));
    }

    [Fact]
    public async Task Failed_import_keeps_a_folder_that_has_files()
    {
        _runner.On("--import", 1, effect: a => File.WriteAllText(Path.Combine(a[2], "ext4.vhdx"), "x"));
        await Assert.ThrowsAsync<WslException>(() => Service().ImportAsync("new", "a.tar"));
        Assert.True(File.Exists(Path.Combine(_root, "new", "ext4.vhdx")));
    }

    [Theory]
    [InlineData("-x")]
    [InlineData("a b")]
    [InlineData("..")]
    [InlineData("SRC")]
    public async Task Bad_or_duplicate_names_never_reach_wsl(string name)
    {
        await Assert.ThrowsAsync<WslException>(() => Service().InstallAsync("Ubuntu", name));
        await Assert.ThrowsAsync<WslException>(() => Service().ImportAsync(name, "a.tar"));
        await Assert.ThrowsAsync<WslException>(() => Service().CloneAsync(Source, name));
        Assert.Empty(_runner.Runs);
    }

    [Fact]
    public async Task Backup_exports_to_partial_then_renames()
    {
        ExportWrites("data");
        var path = await Service().BackupAsync(Source, Backups);

        Assert.Equal(["--terminate", "--export"], Verbs());
        Assert.Equal(["--export", "src", path + ".partial", "--format", "tar"], _runner.Runs[1].Args);
        Assert.Matches(@"^src-\d{8}-\d{6}\.tar$", Path.GetFileName(path));
        Assert.Equal("data", File.ReadAllText(path));
        Assert.Single(Directory.GetFiles(Backups));
    }

    [Fact]
    public async Task Delete_unregisters_once_and_only_after_the_backup_is_final()
    {
        ExportWrites("data");
        var backedUpBeforeDelete = false;
        _runner.On("--unregister", effect: _ => backedUpBeforeDelete = Directory.GetFiles(Backups, "*.tar").Length == 1);

        await Service().DeleteAsync(Source, Backups);

        Assert.Equal(["--terminate", "--export", "--unregister"], Verbs());
        Assert.Equal(["--unregister", "src"], _runner.Runs[2].Args);
        Assert.True(backedUpBeforeDelete);
    }

    [Fact]
    public async Task Delete_without_backup_only_unregisters()
    {
        await Service().DeleteAsync(Source, null);
        Assert.Equal(["--unregister", "src"], _runner.Runs.Single().Args);
    }

    [Theory]
    [InlineData("export fails")]
    [InlineData("export fails after writing")]
    [InlineData("no file")]
    [InlineData("empty file")]
    [InlineData("terminate fails")]
    [InlineData("no space")]
    public async Task Delete_never_unregisters_when_backup_fails(string how)
    {
        switch (how)
        {
            case "export fails": _runner.On("--export", 1); break;
            case "export fails after writing": _runner.On("--export", 1, effect: a => File.WriteAllText(a[2], "half")); break;
            case "empty file": ExportWrites(""); break;
            case "terminate fails": _runner.On("--terminate", 1); break;
        }

        await Assert.ThrowsAsync<WslException>(() => Service(how == "no space" ? 9 : long.MaxValue).DeleteAsync(Source, Backups));

        Assert.Equal(0, _runner.CountOf("--unregister"));
        Assert.Empty(Directory.Exists(Backups) ? Directory.GetFiles(Backups) : []);
    }

    [Fact]
    public async Task Clone_runs_every_step_in_order_and_cleans_up()
    {
        _runner.On("id", stdOut: "user\n");
        ExportWrites("disk");

        await Service().CloneAsync(Source, "new");

        var temp = _runner.Runs[2].Args[2];
        Assert.Equal(["-d", "src", "--exec", "id", "-un"], _runner.Runs[0].Args);
        Assert.Equal(["--terminate", "src"], _runner.Runs[1].Args);
        Assert.Equal(["--export", "src", temp, "--format", "tar"], _runner.Runs[2].Args);
        Assert.Equal(["--import", "new", Path.Combine(_root, "new"), temp], _runner.Runs[3].Args);
        Assert.Equal(["--manage", "new", "--set-default-user", "user"], _runner.Runs[4].Args);
        Assert.Equal(5, _runner.Runs.Count);
        Assert.EndsWith(".tar", temp);
        Assert.False(File.Exists(temp));
    }

    [Theory]
    [InlineData("id", "id")]
    [InlineData("--terminate", "id,--terminate")]
    [InlineData("--export", "id,--terminate,--export")]
    [InlineData("--import", "id,--terminate,--export,--import")]
    [InlineData("--manage", "id,--terminate,--export,--import,--manage")]
    public async Task Clone_stops_at_the_failing_step_and_removes_temp(string failing, string expected)
    {
        _runner.On(failing, 1, effect: a => { if (failing == "--export") File.WriteAllText(a[2], "half"); });
        _runner.On("id", stdOut: "user\n");
        ExportWrites("disk");

        await Assert.ThrowsAsync<WslException>(() => Service().CloneAsync(Source, "new"));

        Assert.Equal(expected.Split(','), Verbs());
        var temp = Path.Combine(_root, ".tmp");
        Assert.Empty(Directory.Exists(temp) ? Directory.GetFiles(temp) : []);
    }

    [Fact]
    public async Task Clone_stops_when_user_name_is_empty()
    {
        await Assert.ThrowsAsync<WslException>(() => Service().CloneAsync(Source, "new"));
        Assert.Equal(["id"], Verbs());
    }

    [Theory]
    [InlineData(19, false)]
    [InlineData(20, true)]
    public async Task Clone_needs_twice_the_disk_size(long free, bool allowed)
    {
        _runner.On("id", stdOut: "user\n");
        var clone = Service(free).CloneAsync(Source, "new");
        if (allowed) await clone;
        else await Assert.ThrowsAsync<WslException>(() => clone);
        Assert.Equal(allowed, _runner.Runs.Count > 0);
    }

    [Fact]
    public async Task Locked_temp_file_does_not_turn_a_finished_clone_into_a_failure()
    {
        FileStream? hold = null;
        _runner.On("id", stdOut: "user\n").On("--export", effect: a => { File.WriteAllText(a[2], "disk"); hold = File.Open(a[2], FileMode.Open, FileAccess.Read, FileShare.Read); });
        try { await Service().CloneAsync(Source, "new"); }
        finally { hold?.Dispose(); }
    }
}
