using System.ComponentModel;

namespace WslManager.Core;

public sealed class WslService(IProcessRunner runner, IDistroRegistry registry, Func<string, long> freeBytes, string installRoot, TimeSpan? networkTimeout = null) : IWslService
{
    private readonly TimeSpan _networkTimeout = networkTimeout ?? TimeSpan.FromSeconds(5);

    private async Task<ProcessResult> Run(string message, IProgress<string>? output, params string[] args)
    {
        var result = await runner.RunAsync("wsl.exe", args, output).ConfigureAwait(false);
        if (result.ExitCode != 0) throw new WslException(message, string.IsNullOrWhiteSpace(result.StdErr) ? result.StdOut.Trim() : result.StdErr.Trim());
        return result;
    }
    private void CheckName(string name)
    {
        var error = DistroName.Validate(name, registry.Read().Select(x => x.Name));
        if (error is not null) throw new WslException(error);
    }
    private static void CheckSpace(string folder, long required, Func<string, long> available)
    {
        var free = available(folder);
        if (free < required) throw new WslException($"저장 공간이 부족합니다. 필요: {required / 1073741824d:F1}GB, 사용 가능: {free / 1073741824d:F1}GB.");
    }
    public async Task<IReadOnlyList<Distro>> ListAsync()
    {
        var distros = registry.Read();
        var running = await RunningNamesAsync().ConfigureAwait(false);
        return distros.Select(d => d with { IsRunning = running.Contains(d.Name) }).ToArray();
    }
    private async Task<HashSet<string>> RunningNamesAsync(CancellationToken ct = default)
    {
        var result = await runner.RunAsync("wsl.exe", ["--list", "--running", "--quiet"], null, ct).ConfigureAwait(false);
        return result.ExitCode == 0 ? result.StdOut.Split('\n').Select(x => x.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase) : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }
    /// <summary>방식을 알아내지 못해도 이미 찾은 IP는 보여줄 수 있도록 예외 대신 Unknown을 돌려준다.</summary>
    private async Task<NetworkReach> ReachAsync(Distro distro, CancellationToken ct)
    {
        try
        {
            var mode = await runner.RunAsync("wsl.exe", ["-d", distro.Name, "--exec", "wslinfo", "--networking-mode"], null, ct).ConfigureAwait(false);
            return mode.ExitCode == 0 ? WslParsers.ParseReach(mode.StdOut) : NetworkReach.Unknown;
        }
        catch (Exception)
        {
            return NetworkReach.Unknown;
        }
    }
    public async Task<DistroNetwork?> GetNetworkAsync(Distro distro)
    {
        using var timeout = new CancellationTokenSource(_networkTimeout);
        try
        {
            // 목록을 읽은 뒤 종료됐을 수 있다. 정지된 배포판에 명령을 보내면 다시 켜진다.
            if (!(await RunningNamesAsync(timeout.Token).ConfigureAwait(false)).Contains(distro.Name)) return null;

            // 경로표만 조회한다. 1.1.1.1에 패킷을 보내지 않는다.
            var route = await runner.RunAsync("wsl.exe", ["-d", distro.Name, "--exec", "ip", "-4", "route", "get", "1.1.1.1"], null, timeout.Token).ConfigureAwait(false);
            if (route.ExitCode != 0 || WslParsers.ParseSourceIp(route.StdOut) is not { } ip) return null;

            return new DistroNetwork(ip, await ReachAsync(distro, timeout.Token).ConfigureAwait(false));
        }
        catch (Exception)
        {
            return null; // 참고용 정보라 어떤 실패도 "확인 불가"로 충분하다.
        }
    }
    public async Task<IReadOnlyList<OnlineDistro>> ListOnlineAsync() => WslParsers.ParseOnline((await Run("온라인 배포판 목록을 가져오지 못했습니다.", null, "--list", "--online").ConfigureAwait(false)).StdOut);
    public void OpenTerminal(Distro distro)
    {
        string[] args = ["wsl.exe", "--distribution-id", distro.Id.ToString("B"), "--cd", "~"];
        try { runner.Start("wt.exe", args); }
        catch (Win32Exception) { runner.Start("wsl.exe", args[1..]); }
    }
    public async Task TerminateAsync(Distro distro) => _ = await Run("배포판을 종료하지 못했습니다.", null, "--terminate", distro.Name).ConfigureAwait(false);
    public async Task InstallAsync(string onlineName, string newName, IProgress<string>? output = null)
    {
        CheckName(newName);
        await Run("배포판을 설치하지 못했습니다.", output, "--install", onlineName, "--name", newName, "--no-launch").ConfigureAwait(false);
    }
    public async Task ImportAsync(string newName, string sourceFile, IProgress<string>? output = null)
    {
        CheckName(newName);
        var destination = Path.Combine(installRoot, newName);
        if (Directory.Exists(destination) && Directory.EnumerateFileSystemEntries(destination).Any()) throw new WslException("대상 폴더가 비어 있지 않습니다.");
        var created = !Directory.Exists(destination);
        if (created) Directory.CreateDirectory(destination);
        try
        {
            var args = new List<string> { "--import", newName, destination, sourceFile };
            if (sourceFile.EndsWith(".vhdx", StringComparison.OrdinalIgnoreCase)) args.Add("--vhd");
            await Run("배포판을 가져오지 못했습니다.", output, [.. args]).ConfigureAwait(false);
        }
        catch
        {
            if (created && Directory.Exists(destination) && !Directory.EnumerateFileSystemEntries(destination).Any()) Directory.Delete(destination);
            throw;
        }
    }
    public async Task CloneAsync(Distro source, string newName, IProgress<string>? output = null)
    {
        CheckName(newName);
        CheckSpace(installRoot, checked(source.DiskBytes * 2), freeBytes);
        var user = (await Run("원본 기본 사용자를 확인하지 못했습니다.", output, "-d", source.Name, "--exec", "id", "-un").ConfigureAwait(false)).StdOut.Trim();
        if (string.IsNullOrWhiteSpace(user)) throw new WslException("원본 기본 사용자를 확인하지 못했습니다.");
        Directory.CreateDirectory(Path.Combine(installRoot, ".tmp"));
        var temp = Path.Combine(installRoot, ".tmp", $"{Guid.NewGuid():N}.tar");
        try
        {
            await TerminateAsync(source).ConfigureAwait(false);
            // vhd 형식은 쓰지 않는다. WSL은 종료한 배포판의 디스크 파일도 한동안 잡고 있어 공유 위반이 난다.
            await Run("복제할 내용을 내보내지 못했습니다.", output, "--export", source.Name, temp, "--format", "tar").ConfigureAwait(false);
            await ImportAsync(newName, temp, output).ConfigureAwait(false);
            try { await Run("복제된 배포판의 기본 사용자를 복원하지 못했습니다.", output, "--manage", newName, "--set-default-user", user).ConfigureAwait(false); }
            catch (WslException ex) { throw new WslException("복제는 완료됐지만 기본 사용자를 되돌리지 못했습니다.", ex.Detail); }
        }
        finally { await TempFile.TryDeleteAsync(temp).ConfigureAwait(false); }
    }
    public async Task<string> BackupAsync(Distro distro, string folder, IProgress<string>? output = null)
    {
        CheckSpace(folder, distro.DiskBytes, freeBytes);
        Directory.CreateDirectory(folder);
        var final = Path.Combine(folder, $"{distro.Name}-{DateTime.Now:yyyyMMdd-HHmmss}.tar");
        var partial = final + ".partial";
        if (File.Exists(final) || File.Exists(partial)) throw new WslException("같은 이름의 백업 파일이 이미 있습니다.");
        try
        {
            await TerminateAsync(distro).ConfigureAwait(false);
            await Run("배포판 백업에 실패했습니다.", output, "--export", distro.Name, partial, "--format", "tar").ConfigureAwait(false);
            if (!File.Exists(partial) || new FileInfo(partial).Length == 0) throw new WslException("백업 파일이 없거나 비어 있습니다.");
            File.Move(partial, final);
            return final;
        }
        finally { await TempFile.TryDeleteAsync(partial).ConfigureAwait(false); }
    }
    public async Task DeleteAsync(Distro distro, string? backupFolder, IProgress<string>? output = null)
    {
        if (backupFolder is not null) await BackupAsync(distro, backupFolder, output).ConfigureAwait(false);
        await Run("배포판을 삭제하지 못했습니다.", output, "--unregister", distro.Name).ConfigureAwait(false);
    }
}
