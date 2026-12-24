using WslManager.Core;
using Xunit;

namespace WslManager.Core.Tests;

public class DistroNameTests
{
    [Fact] public void ValidAndInvalidNames() { Assert.Null(DistroName.Validate("dev-1", [])); foreach (var n in new[] { "", "-x", "a b", "a;b", new string('a', 65), "ubuntu-24.04" }) Assert.NotNull(DistroName.Validate(n, ["Ubuntu-24.04"])); }
}
