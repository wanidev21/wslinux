namespace WslManager.Core;

public sealed record Distro(Guid Id, string Name, int Version, bool IsDefault, bool IsRunning, string BasePath, long DiskBytes);
public sealed record OnlineDistro(string Name, string FriendlyName);

/// <summary>배포판의 IP로 어디서 접속할 수 있는지.</summary>
public enum NetworkReach { Unknown, ThisPcOnly, SameNetwork }
public sealed record DistroNetwork(string Ip, NetworkReach Reach);
public sealed record ProcessResult(int ExitCode, string StdOut, string StdErr);

/// <summary>.wslconfig의 [wsl2] 값. null은 파일에 없음(WSL 기본값 사용)을 뜻한다.</summary>
public sealed record ResourceSettings(int? MemoryGb, int? Processors, int? SwapGb);
public sealed record HostInfo(double TotalMemoryGb, int LogicalProcessors);
public sealed record ResourcePreset(string Name, ResourceSettings Settings, bool Recommended);
public sealed record EffectiveResources(double MemoryGb, int Processors);

/// <summary>사용자에게 보여줄 한국어 메시지와 wsl.exe 원문(<see cref="Detail"/>).</summary>
public sealed class WslException(string message, string detail = "") : Exception(message)
{
    public string Detail { get; } = detail;
}

public interface IProcessRunner
{
    /// <summary>끝날 때까지 기다린다. 0이 아닌 종료 코드는 예외가 아니라 결과로 돌려준다.</summary>
    Task<ProcessResult> RunAsync(string file, IReadOnlyList<string> args, IProgress<string>? output = null, CancellationToken ct = default);

    /// <summary>창을 띄우고 기다리지 않는다. 실행 파일이 없으면 <see cref="System.ComponentModel.Win32Exception"/>.</summary>
    void Start(string file, IReadOnlyList<string> args);
}

public interface IDistroRegistry
{
    /// <summary>설치가 끝난 배포판. IsRunning은 항상 false.</summary>
    IReadOnlyList<Distro> Read();
}

public interface IWslService
{
    Task<IReadOnlyList<Distro>> ListAsync();
    Task<IReadOnlyList<OnlineDistro>> ListOnlineAsync();

    /// <summary>정지 상태이거나 조회에 실패하면 null. 예외를 던지지 않고, 정지된 배포판을 켜지 않는다.</summary>
    Task<DistroNetwork?> GetNetworkAsync(Distro distro);
    void OpenTerminal(Distro distro);
    Task TerminateAsync(Distro distro);
    Task InstallAsync(string onlineName, string newName, IProgress<string>? output = null);
    Task ImportAsync(string newName, string sourceFile, IProgress<string>? output = null);
    Task CloneAsync(Distro source, string newName, IProgress<string>? output = null);

    /// <summary>만들어진 백업 파일의 경로를 돌려준다.</summary>
    Task<string> BackupAsync(Distro distro, string folder, IProgress<string>? output = null);

    /// <summary>backupFolder가 null이면 백업 없이 삭제한다. 백업이 실패하면 삭제하지 않는다.</summary>
    Task DeleteAsync(Distro distro, string? backupFolder, IProgress<string>? output = null);
}

public interface IResourceService
{
    HostInfo GetHost();
    ResourceSettings ReadCurrent();
    IReadOnlyList<ResourcePreset> GetPresets(HostInfo host);

    /// <summary>한국어 오류 목록. 비어 있으면 유효하다.</summary>
    IReadOnlyList<string> Validate(ResourceSettings settings, HostInfo host);

    /// <summary>null인 항목은 파일에서 키를 제거한다.</summary>
    void Save(ResourceSettings settings);

    /// <summary>WSL 전체를 종료한 뒤 probe 배포판을 켜서 실제 적용된 값을 잰다.</summary>
    Task<EffectiveResources> ApplyNowAsync(Distro probe);
}