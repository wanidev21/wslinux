using Microsoft.Win32;

namespace WslManager.Core;

public sealed class DistroRegistry : IDistroRegistry
{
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
            result.Add(new(id, name, Convert.ToInt32(key.GetValue("Version", 2)), id == defaultId, false, basePath, bytes));
        }
        return result;
    }
}
