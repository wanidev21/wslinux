using Microsoft.Win32;

namespace WslManager.Core;

public sealed class DistroRegistry : IDistroRegistry
{
    /// <summary>레지스트리의 Version은 파일 시스템 형식이라 WSL1에서도 2다. Flags의 0x8(VM 모드)이 WSL2를 뜻한다.</summary>
    public static int WslVersion(int flags) => (flags & 0x8) != 0 ? 2 : 1;

    public IReadOnlyList<Distro> Read()
    {
        var result = new List<Distro>();
        using var root = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Lxss");
        if (root is null) return result;
        var defaultId = Guid.TryParse(root.GetValue("DefaultDistribution")?.ToString(), out var parsed) ? parsed : Guid.Empty;
        foreach (var keyName in root.GetSubKeyNames())
        {
            if (!Guid.TryParse(keyName, out var id)) continue;
            using var key = root.OpenSubKey(keyName);
            if (key is null || Convert.ToInt32(key.GetValue("State", 0)) != 1) continue;
            var name = key.GetValue("DistributionName") as string;
            if (string.IsNullOrWhiteSpace(name)) continue;
            var basePath = (key.GetValue("BasePath") as string ?? "").Replace(@"\\?\", "", StringComparison.Ordinal);
            var vhdName = key.GetValue("VhdFileName") as string ?? "ext4.vhdx";
            var diskPath = Path.Combine(basePath, vhdName);
            var bytes = File.Exists(diskPath) ? new FileInfo(diskPath).Length : 0;
            result.Add(new(id, name, WslVersion(Convert.ToInt32(key.GetValue("Flags", 0))), id == defaultId, false, basePath, bytes));
        }
        return result;
    }
}
