using WslManager.Core;
using Xunit;

namespace WslManager.Core.Tests;

public class WslConfigFileTests
{
    [Theory][InlineData("4294967296", 4)][InlineData("6GB", 6)][InlineData("6144MB", 6)] public void ReadsMemory(string value, int expected) => Assert.Equal(expected, WslConfigFile.Read($"[other]\nmemory=1GB\n[wsl2]\nMemory = {value}\n").MemoryGb);
    [Fact] public void UpdatePreservesOtherContent() { var s = "; hi\r\n[experimental]\r\nmemory=7GB\r\n[wsl2]\r\nfoo=bar\r\nMEMORY=2GB\r\nmemory=3GB\r\n"; var result = WslConfigFile.Update(s, new(4, null, 0)); Assert.Contains("; hi\r\n[experimental]\r\nmemory=7GB", result); Assert.Contains("foo=bar", result); Assert.Equal(4, WslConfigFile.Read(result).MemoryGb); Assert.DoesNotContain("memory=3GB", result); Assert.DoesNotContain("processors=", result); }
    [Fact] public void AddsSection() => Assert.Contains("[wsl2]", WslConfigFile.Update("; comment\n", new(4, 2, 1)));
    [Theory][InlineData("4500MB", 4)][InlineData("100MB", 1)][InlineData("0", 0)]
    public void RoundsSizes(string value, int expected) => Assert.Equal(expected, WslConfigFile.Read($"[wsl2]\nmemory={value}").MemoryGb);
    [Fact] public void UpdatesRepeatedSections() { var text = "[wsl2]\nmemory=2GB\n[other]\nx=1\n[wsl2]\nmemory=3GB\n"; var result = WslConfigFile.Update(text, new(4, null, null)); Assert.Equal(4, WslConfigFile.Read(result).MemoryGb); Assert.DoesNotContain("memory=3GB", result); }
    [Fact] public void PreservesMixedNewlinesAndComment() { var text = "[wsl2]\r\nmemory=2GB # note\nfoo=bar"; var result = WslConfigFile.Update(text, new(4, null, null)); Assert.Contains("memory=4GB # note\nfoo=bar", result); Assert.EndsWith("foo=bar", result); }

    [Theory]
    [InlineData("[wsl2]\nmemory=4294967296\n")]
    [InlineData("[WSL2]\r\nMemory = 4GB ; keep\r\n")]
    public void Same_value_leaves_text_untouched(string text) => Assert.Equal(text, WslConfigFile.Update(text, new(4, null, null)));

    [Theory]
    [InlineData("")]
    [InlineData("[wsl2]")]
    [InlineData("[wsl2]\nswapFile=C:\\\\a.vhdx\n#memory=1GB\nswap=9GB")]
    [InlineData("[experimental]\nsparseVhd=true")]
    [InlineData("[wsl2]\r\nmemory=1GB\nprocessors=2\r\n[x]\n[wsl2]\nswap=3GB\nmemory=2GB\n")]
    public void Whatever_was_there_reading_back_gives_what_was_saved(string text)
    {
        var updated = WslConfigFile.Update(text, new(6, 6, 2));
        Assert.Equal(new ResourceSettings(6, 6, 2), WslConfigFile.Read(updated));
        foreach (var kept in new[] { "swapFile=C:\\\\a.vhdx", "#memory=1GB", "sparseVhd=true" })
            Assert.Equal(text.Contains(kept), updated.Contains(kept));
        Assert.Equal(new ResourceSettings(null, null, null), WslConfigFile.Read(WslConfigFile.Update(updated, new(null, null, null))));
    }
}
