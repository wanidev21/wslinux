using System.ComponentModel;
using WslManager.Core;
using Xunit;

namespace WslManager.Core.Tests;

public class WslServiceNetworkTests
{
    private const string Route = "1.1.1.1 via 192.168.192.1 dev eth0 src 192.168.200.15 uid 1000 \n    cache \n";
    private static readonly Distro D = new(Guid.NewGuid(), "Ubuntu-24.04", 2, true, true, "", 10);

    private sealed class Registry : IDistroRegistry { public IReadOnlyList<Distro> Read() => [D]; }

    /// <summary>모든 호출을 같은 방식으로 처리하는 IProcessRunner.</summary>
    private sealed class StubRunner(Func<IReadOnlyList<string>, CancellationToken, Task<ProcessResult>> run) : IProcessRunner
    {
        public Task<ProcessResult> RunAsync(string file, IReadOnlyList<string> args, IProgress<string>? output = null, CancellationToken ct = default) => run(args, ct);
        public void Start(string file, IReadOnlyList<string> args) => throw new NotSupportedException();
    }

    private static WslService Service(IProcessRunner runner, TimeSpan? timeout = null) => new(runner, new Registry(), _ => long.MaxValue, Path.GetTempPath(), timeout);
    private static FakeProcessRunner Running() => new FakeProcessRunner().On("--running", stdOut: "Ubuntu-24.04\n");

    [Fact]
    public async Task ReturnsIpAndReach()
    {
        var r = Running().On("route", stdOut: Route).On("--networking-mode", stdOut: "nat\n");

        Assert.Equal(new DistroNetwork("192.168.200.15", NetworkReach.ThisPcOnly), await Service(r).GetNetworkAsync(D));
        Assert.Equal(["-d", "Ubuntu-24.04", "--exec", "ip", "-4", "route", "get", "1.1.1.1"], r.Runs.Single(c => c.Args.Contains("route")).Args);
    }

    [Fact]
    public async Task StoppedDistroIsNotTouched()
    {
        var r = new FakeProcessRunner().On("--running", stdOut: "").On("route", stdOut: Route);

        Assert.Null(await Service(r).GetNetworkAsync(D));
        Assert.Equal(0, r.CountOf("--exec"));
    }

    [Fact]
    public async Task IpFailureReturnsNull()
    {
        var r = Running().On("route", 127, stdErr: "ip: not found");

        Assert.Null(await Service(r).GetNetworkAsync(D));
    }

    [Fact]
    public async Task UnknownModeKeepsIp()
    {
        var r = Running().On("route", stdOut: Route).On("--networking-mode", 127, stdOut: "nat\n");

        Assert.Equal(new DistroNetwork("192.168.200.15", NetworkReach.Unknown), await Service(r).GetNetworkAsync(D));
    }

    [Fact]
    public async Task TimeoutReturnsNull()
    {
        var r = new StubRunner(async (_, ct) => { await Task.Delay(Timeout.Infinite, ct); throw new InvalidOperationException(); });

        Assert.Null(await Service(r, TimeSpan.FromMilliseconds(50)).GetNetworkAsync(D).WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task HangingModeKeepsIp()
    {
        var r = new StubRunner(async (args, ct) =>
        {
            if (args.Contains("--networking-mode")) await Task.Delay(Timeout.Infinite, ct);
            return new ProcessResult(0, args.Contains("route") ? Route : "Ubuntu-24.04\n", "");
        });

        Assert.Equal(new DistroNetwork("192.168.200.15", NetworkReach.Unknown), await Service(r, TimeSpan.FromMilliseconds(200)).GetNetworkAsync(D).WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task MissingWslReturnsNull()
    {
        var r = new StubRunner((_, _) => throw new Win32Exception(2));

        Assert.Null(await Service(r).GetNetworkAsync(D));
    }
}
