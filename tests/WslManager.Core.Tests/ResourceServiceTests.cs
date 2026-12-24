using System.Text;
using WslManager.Core;

namespace WslManager.Core.Tests;

public sealed class ResourceServiceTests : IDisposable
{
    private static readonly HostInfo Host = new(15.2, 8);
    private static readonly Distro Probe = new(Guid.NewGuid(), "probe", 2, true, false, "", 0);
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"wslmgr-{Guid.NewGuid():N}");
    private readonly FakeProcessRunner _runner = new();

    public ResourceServiceTests() => Directory.CreateDirectory(_folder);
    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Config => Path.Combine(_folder, ".wslconfig");
    private ResourceService Service() => new(_runner, () => Host, Config);

    [Fact]
    public void Presets_match_the_spec_for_this_class_of_laptop()
    {
        var presets = Service().GetPresets(Host);
        Assert.Equal(new ResourcePreset[]
        {
            new("절약", new(4, 4, 1), false),
            new("권장", new(6, 6, 2), true),
            new("성능", new(8, 8, 2), false),
        }, presets);
        Assert.All(presets, p => Assert.Empty(Service().Validate(p.Settings, Host)));
    }

    [Theory]
    [InlineData(13, 8, 0, true)]
    [InlineData(1, 1, 64, true)]
    [InlineData(null, null, null, true)]
    [InlineData(14, null, null, false)]
    [InlineData(0, null, null, false)]
    [InlineData(null, 9, null, false)]
    [InlineData(null, 0, null, false)]
    [InlineData(null, null, 65, false)]
    [InlineData(null, null, -1, false)]
    public void Validate_enforces_ranges(int? memory, int? cores, int? swap, bool valid)
        => Assert.Equal(valid, Service().Validate(new(memory, cores, swap), Host).Count == 0);

    [Fact]
    public void Save_creates_a_missing_file()
    {
        Service().Save(new(6, 6, 2));
        Assert.Equal(new ResourceSettings(6, 6, 2), Service().ReadCurrent());
        Assert.False(File.Exists(Config + ".bak"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Save_keeps_bom_state_and_backs_up_the_original_bytes(bool bom)
    {
        var original = new UTF8Encoding(bom).GetPreamble().Concat(Encoding.UTF8.GetBytes("# 메모\n[wsl2]\nmemory=2GB\n")).ToArray();
        File.WriteAllBytes(Config, original);

        Service().Save(new(4, null, null));

        var saved = File.ReadAllBytes(Config);
        Assert.Equal(original, File.ReadAllBytes(Config + ".bak"));
        Assert.Equal(bom, saved.AsSpan().StartsWith(Encoding.UTF8.Preamble));
        Assert.EndsWith("# 메모\n[wsl2]\nmemory=4GB\n", Encoding.UTF8.GetString(saved));
        Assert.Equal(2, Directory.GetFiles(_folder).Length);
    }

    [Fact]
    public void Save_refuses_non_utf8_and_touches_nothing()
    {
        byte[] original = [0x23, 0xB8, 0xDE, 0xB8, 0xF0, 0x0A]; // CP949 "#메모"
        File.WriteAllBytes(Config, original);
        Assert.Throws<WslException>(() => Service().Save(new(4, null, null)));
        Assert.Equal(original, File.ReadAllBytes(Config));
        Assert.Single(Directory.GetFiles(_folder));
    }

    [Fact]
    public void Save_refuses_out_of_range_values()
    {
        Assert.Throws<WslException>(() => Service().Save(new(99, null, null)));
        Assert.False(File.Exists(Config));
    }

    [Fact]
    public async Task Apply_shuts_down_then_measures()
    {
        _runner.On("nproc", stdOut: "6\n").On("/proc/meminfo", stdOut: "MemTotal:        6087000 kB\nMemFree: 1 kB\n");

        var actual = await Service().ApplyNowAsync(Probe);

        Assert.Equal(6, actual.Processors);
        Assert.InRange(actual.MemoryGb, 5.7, 5.9);
        Assert.Equal(["--shutdown"], _runner.Runs[0].Args);
        Assert.Equal(["-d", "probe", "--exec", "nproc"], _runner.Runs[1].Args);
        Assert.Equal(["-d", "probe", "--exec", "cat", "/proc/meminfo"], _runner.Runs[2].Args);
    }

    [Theory]
    [InlineData("--shutdown", 1, "")]
    [InlineData("nproc", 1, "")]
    [InlineData("/proc/meminfo", 1, "")]
    [InlineData("nproc", 0, "garbage")]
    [InlineData("/proc/meminfo", 0, "garbage")]
    public async Task Apply_reports_failure_instead_of_guessing(string step, int exit, string output)
    {
        _runner.On(step, exit, output).On("nproc", stdOut: "6\n").On("/proc/meminfo", stdOut: "MemTotal: 6087000 kB\n");
        await Assert.ThrowsAsync<WslException>(() => Service().ApplyNowAsync(Probe));
    }

    [Theory]
    [InlineData(3.9, 2)]
    [InlineData(7.8, 4)]
    [InlineData(520, 64)]
    public void Presets_are_always_savable(double memory, int cores)
    {
        var host = new HostInfo(memory, cores);
        Assert.All(Service().GetPresets(host), p => Assert.Empty(Service().Validate(p.Settings, host)));
    }

    [Fact]
    public async Task Apply_refuses_a_wsl1_probe_before_shutting_down()
    {
        await Assert.ThrowsAsync<WslException>(() => Service().ApplyNowAsync(Probe with { Version = 1 }));
        Assert.Empty(_runner.Runs);
    }
}
