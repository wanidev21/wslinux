using WslManager.Core;
using Xunit;

namespace WslManager.Core.Tests;

public class DistroNameTests
{
    [Fact] public void ValidAndInvalidNames() { Assert.Null(DistroName.Validate("dev-1", [])); foreach (var n in new[] { "", "-x", "a b", "a;b", new string('a', 65), "ubuntu-24.04" }) Assert.NotNull(DistroName.Validate(n, ["Ubuntu-24.04"])); }

    [Theory]
    [InlineData("CON")]
    [InlineData("nul")]
    [InlineData("com1.x")]
    [InlineData("dev.")]
    public void Names_windows_cannot_use_as_folders_are_rejected(string name) => Assert.NotNull(DistroName.Validate(name, []));

    [Theory]
    [InlineData("console")]
    [InlineData("com10")]
    public void Similar_but_legal_names_are_allowed(string name) => Assert.Null(DistroName.Validate(name, []));

    [Theory]
    [InlineData(15, 2)]
    [InlineData(7, 1)]
    public void Wsl_version_comes_from_flags(int flags, int version) => Assert.Equal(version, DistroRegistry.WslVersion(flags));
}
