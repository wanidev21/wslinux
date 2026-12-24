using System.Text;
using System.Text.RegularExpressions;

namespace WslManager.Core;

public sealed class ResourceService(IProcessRunner runner, Func<HostInfo> host, string configPath) : IResourceService
{
    public HostInfo GetHost() => host();
    public ResourceSettings ReadCurrent() => WslConfigFile.Read(File.Exists(configPath) ? File.ReadAllText(configPath) : "");
    public IReadOnlyList<ResourcePreset> GetPresets(HostInfo info)
    {
        static int Memory(double total, double ratio) => Math.Clamp((int)Math.Round(total * ratio, MidpointRounding.AwayFromZero), 1, Math.Max(1, (int)Math.Floor(total) - 2));
        static int Core(int total, double ratio) => Math.Max(1, (int)Math.Floor(total * ratio));
        static ResourceSettings Setting(HostInfo h, double m, double c) { var gb = Memory(h.TotalMemoryGb, m); return new(gb, Core(h.LogicalProcessors, c), Math.Min(64, (int)Math.Ceiling(gb * .25))); }
        return [new("절약", Setting(info, .25, .5), false), new("권장", Setting(info, .4, .75), true), new("성능", Setting(info, .5, 1), false)];
    }
    public IReadOnlyList<string> Validate(ResourceSettings settings, HostInfo info)
    {
        var errors = new List<string>();
        if (settings.MemoryGb is int memory && (memory < 1 || memory > Math.Floor(info.TotalMemoryGb) - 2)) errors.Add($"메모리는 1~{Math.Max(0, Math.Floor(info.TotalMemoryGb) - 2):0}GB여야 합니다.");
        if (settings.Processors is int processors && (processors < 1 || processors > info.LogicalProcessors)) errors.Add($"코어는 1~{info.LogicalProcessors}개여야 합니다.");
        if (settings.SwapGb is int swap && (swap < 0 || swap > 64)) errors.Add("스왑은 0~64GB여야 합니다.");
        return errors;
    }
    public void Save(ResourceSettings settings)
    {
        var errors = Validate(settings, host());
        if (errors.Count > 0) throw new WslException(string.Join(" ", errors));
        string old;
        try { old = File.Exists(configPath) ? new UTF8Encoding(false, true).GetString(File.ReadAllBytes(configPath)) : ""; }
        catch (DecoderFallbackException) { throw new WslException(".wslconfig가 UTF-8이 아니어서 수정하지 않았습니다."); }
        var updated = WslConfigFile.Update(old, settings);
        var parent = Path.GetDirectoryName(Path.GetFullPath(configPath))!;
        Directory.CreateDirectory(parent);
        var temp = Path.Combine(parent, $".{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temp, updated, new UTF8Encoding(false));
            if (File.Exists(configPath))
            {
                try { File.Replace(temp, configPath, configPath + ".bak"); }
                catch (UnauthorizedAccessException)
                {
                    // Some filesystems do not support ReplaceFile. Keep the original
                    // until the replacement is fully written, then use an overwrite move.
                    File.Copy(configPath, configPath + ".bak", true);
                    File.Move(temp, configPath, true);
                }
            }
            else File.Move(temp, configPath);
        }
        finally { try { File.Delete(temp); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } }
    }
    public async Task<EffectiveResources> ApplyNowAsync(Distro probe)
    {
        async Task<string> Run(string[] args)
        {
            var r = await runner.RunAsync("wsl.exe", args).ConfigureAwait(false);
            if (r.ExitCode != 0) throw new WslException("리소스 적용을 확인하지 못했습니다.", string.IsNullOrWhiteSpace(r.StdErr) ? r.StdOut.Trim() : r.StdErr.Trim());
            return r.StdOut;
        }
        if (probe.Version != 2) throw new WslException("WSL2 배포판이 있어야 적용된 값을 확인할 수 있습니다.");
        await Run(["--shutdown"]).ConfigureAwait(false);
        var coresText = await Run(["-d", probe.Name, "--exec", "nproc"]).ConfigureAwait(false);
        var memoryText = await Run(["-d", probe.Name, "--exec", "cat", "/proc/meminfo"]).ConfigureAwait(false);
        var match = Regex.Match(memoryText, @"(?m)^MemTotal:\s*(\d+)\s+kB\b");
        if (!int.TryParse(coresText.Trim(), out var cores) || cores < 1 || !match.Success || !long.TryParse(match.Groups[1].Value, out var kb) || kb < 1) throw new WslException("적용된 리소스 값을 해석하지 못했습니다.");
        return new(kb / 1024d / 1024d, cores);
    }
}
