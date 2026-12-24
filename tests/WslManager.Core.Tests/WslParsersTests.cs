using WslManager.Core;
using Xunit;

namespace WslManager.Core.Tests;

public class WslParsersTests
{
    [Fact] public void OnlineTableSkipsPreamble() => Assert.Contains(new OnlineDistro("Ubuntu-24.04", "Ubuntu 24.04 LTS"), WslParsers.ParseOnline("안내 문구\nNAME  FRIENDLY NAME\nUbuntu-24.04  Ubuntu 24.04 LTS\n"));
}
