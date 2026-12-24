using WslManager.Core;
using Xunit;

namespace WslManager.Core.Tests;

public class WslServiceListTests
{
    private static readonly Distro D = new(Guid.NewGuid(), "Ubuntu-24.04", 2, true, false, "", 10);
    private sealed class Registry : IDistroRegistry { public IReadOnlyList<Distro> Read() => [D]; }
    private static WslService Service(FakeProcessRunner runner) => new(runner, new Registry(), _ => long.MaxValue, Path.GetTempPath());

    [Fact] public async Task RunningRequiresExactLine() { var r = new FakeProcessRunner().On("--running", stdOut: " ubuntu-24.04 \nUbuntu-24.04-extra\n"); Assert.True(Assert.Single(await Service(r).ListAsync()).IsRunning); }
    [Fact] public async Task RunningFailureMeansStopped() { var r = new FakeProcessRunner().On("--running", 1, "실행 중인 배포판이 없습니다"); Assert.False(Assert.Single(await Service(r).ListAsync()).IsRunning); }
    [Fact] public void TerminalFallback() { var r = new FakeProcessRunner(); Service(r).OpenTerminal(D); Assert.Equal(["wsl.exe", "--distribution-id", D.Id.ToString("B"), "--cd", "~"], r.Starts[0].Args); r.MissingFiles.Add("wt.exe"); Service(r).OpenTerminal(D); Assert.Equal("wsl.exe", r.Starts[1].File); }
    [Fact] public async Task TerminateErrorContainsDetail() { var r = new FakeProcessRunner().On("--terminate", 1, stdErr: "failed"); var e = await Assert.ThrowsAsync<WslException>(() => Service(r).TerminateAsync(D)); Assert.Equal("failed", e.Detail); }
}
