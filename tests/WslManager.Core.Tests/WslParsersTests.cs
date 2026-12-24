using WslManager.Core;
using Xunit;

namespace WslManager.Core.Tests;

public class WslParsersTests
{
    [Fact] public void OnlineTableSkipsPreamble() => Assert.Contains(new OnlineDistro("Ubuntu-24.04", "Ubuntu 24.04 LTS"), WslParsers.ParseOnline("안내 문구\nNAME  FRIENDLY NAME\nUbuntu-24.04  Ubuntu 24.04 LTS\n"));

    [Theory]
    [InlineData("1.1.1.1 via 192.168.192.1 dev eth0 src 192.168.200.15 uid 1000 \n    cache \n", "192.168.200.15")]
    [InlineData("1.1.1.1 via 192.168.192.1 dev eth0\n", null)]
    [InlineData("1.1.1.1 dev eth0 src 999.1.1.1\n", null)]
    [InlineData("", null)]
    public void SourceIp(string text, string? expected) => Assert.Equal(expected, WslParsers.ParseSourceIp(text));

    [Theory]
    [InlineData("nat\n", NetworkReach.ThisPcOnly)]
    [InlineData("mirrored\n", NetworkReach.SameNetwork)]
    [InlineData("virtioproxy\n", NetworkReach.Unknown)]
    [InlineData("", NetworkReach.Unknown)]
    public void Reach(string text, NetworkReach expected) => Assert.Equal(expected, WslParsers.ParseReach(text));
}
