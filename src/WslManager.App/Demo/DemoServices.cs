using WslManager.Core;

namespace WslManager.App.Demo;

public sealed class DemoWslService : IWslService
{
    private const long GiB = 1024L * 1024L * 1024L;

    private readonly object _gate = new();
    private readonly List<Distro> _distros =
    [
        new Distro(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            "Ubuntu-24.04",
            2,
            IsDefault: true,
            IsRunning: true,
            BasePath: @"C:\WSL\Demo\Ubuntu-24.04",
            DiskBytes: (long)(3.4 * GiB)),
        new Distro(
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            "Debian",
            2,
            IsDefault: false,
            IsRunning: false,
            BasePath: @"C:\WSL\Demo\Debian",
            DiskBytes: (long)(1.7 * GiB)),
        new Distro(
            Guid.Parse("33333333-3333-3333-3333-333333333333"),
            "Ubuntu-22.04",
            2,
            IsDefault: false,
            IsRunning: false,
            BasePath: @"C:\WSL\Demo\Ubuntu-22.04",
            DiskBytes: (long)(5.2 * GiB)),
    ];

    private readonly IReadOnlyList<OnlineDistro> _onlineDistros =
    [
        new OnlineDistro("Ubuntu-24.04", "Ubuntu 24.04 LTS"),
        new OnlineDistro("Ubuntu-22.04", "Ubuntu 22.04 LTS"),
        new OnlineDistro("Ubuntu", "Ubuntu"),
        new OnlineDistro("Debian", "Debian GNU/Linux"),
        new OnlineDistro("kali-linux", "Kali Linux Rolling"),
        new OnlineDistro("openSUSE-Tumbleweed", "openSUSE Tumbleweed"),
        new OnlineDistro("AlmaLinux-9", "AlmaLinux OS 9"),
    ];

    public Task<IReadOnlyList<Distro>> ListAsync()
    {
        lock (_gate)
        {
            IReadOnlyList<Distro> snapshot = _distros.ToList();
            return Task.FromResult(snapshot);
        }
    }

    public async Task<IReadOnlyList<OnlineDistro>> ListOnlineAsync()
    {
        await Task.Delay(300);
        return _onlineDistros;
    }

    public async Task<DistroNetwork?> GetNetworkAsync(Distro distro)
    {
        await Task.Delay(800);

        lock (_gate)
        {
            if (!_distros.Any(d => d.Id == distro.Id && d.IsRunning))
            {
                return null;
            }
        }

        return distro.Name switch
        {
            "Ubuntu-24.04" => new DistroNetwork("172.20.0.2", NetworkReach.ThisPcOnly),
            "Debian" => new DistroNetwork("192.168.0.10", NetworkReach.SameNetwork),
            "Ubuntu-22.04" => null,
            _ => new DistroNetwork("172.20.0.2", NetworkReach.Unknown),
        };
    }

    public void OpenTerminal(Distro distro)
    {
        ThrowIfSimulatedFailure(distro.Name, "터미널을 열 수 없습니다.");

        lock (_gate)
        {
            int index = _distros.FindIndex(d => d.Id == distro.Id);
            if (index >= 0 && !_distros[index].IsRunning)
            {
                _distros[index] = _distros[index] with { IsRunning = true };
            }
        }
    }

    public async Task TerminateAsync(Distro distro)
    {
        await Task.Delay(2000);
        ThrowIfSimulatedFailure(distro.Name, $"'{distro.Name}' 종료에 실패했습니다.");

        lock (_gate)
        {
            int index = _distros.FindIndex(d => d.Id == distro.Id);
            if (index >= 0)
            {
                _distros[index] = _distros[index] with { IsRunning = false };
            }
        }
    }

    public async Task InstallAsync(string onlineName, string newName, IProgress<string>? output = null)
    {
        output?.Report($"[데모] wsl --install {onlineName} --name {newName} --no-launch");
        await Task.Delay(600);
        output?.Report($"[데모] {onlineName} 이미지를 내려받는 중...");
        await Task.Delay(700);
        output?.Report($"[데모] '{newName}' 배포판을 등록하는 중...");
        await Task.Delay(700);

        ThrowIfSimulatedFailure(newName, $"'{newName}' 설치에 실패했습니다.");

        lock (_gate)
        {
            bool isDefault = _distros.Count == 0;
            _distros.Add(new Distro(
                Guid.NewGuid(),
                newName,
                2,
                IsDefault: isDefault,
                IsRunning: false,
                BasePath: $@"C:\WSL\Demo\{newName}",
                DiskBytes: (long)(1.2 * GiB)));
        }

        output?.Report($"[데모] '{newName}' 설치 완료.");
    }

    public async Task ImportAsync(string newName, string sourceFile, IProgress<string>? output = null)
    {
        output?.Report($"[데모] wsl --import {newName} C:\\WSL\\Demo\\{newName} {sourceFile}");
        await Task.Delay(700);
        output?.Report("[데모] 백업 파일에서 배포판을 가져오는 중...");
        await Task.Delay(1300);

        ThrowIfSimulatedFailure(newName, $"'{newName}' 가져오기에 실패했습니다.");

        lock (_gate)
        {
            bool isDefault = _distros.Count == 0;
            _distros.Add(new Distro(
                Guid.NewGuid(),
                newName,
                2,
                IsDefault: isDefault,
                IsRunning: false,
                BasePath: $@"C:\WSL\Demo\{newName}",
                DiskBytes: (long)(2.1 * GiB)));
        }

        output?.Report($"[데모] '{newName}' 가져오기 완료.");
    }

    public async Task CloneAsync(Distro source, string newName, IProgress<string>? output = null)
    {
        output?.Report($"[데모] '{source.Name}'의 기본 사용자를 확인하는 중...");
        await Task.Delay(400);
        output?.Report($"[데모] '{source.Name}' 종료 및 VHD 내보내기 중...");
        await Task.Delay(600);
        output?.Report($"[데모] '{newName}'(으)로 VHD 가져오는 중...");
        await Task.Delay(600);
        output?.Report($"[데모] '{newName}' 기본 사용자 복원 중...");
        await Task.Delay(400);

        ThrowIfSimulatedFailure(source.Name, $"'{source.Name}' 복제에 실패했습니다.");
        ThrowIfSimulatedFailure(newName, $"'{newName}'(으)로 복제에 실패했습니다.");

        lock (_gate)
        {
            int srcIndex = _distros.FindIndex(d => d.Id == source.Id);
            if (srcIndex >= 0)
            {
                _distros[srcIndex] = _distros[srcIndex] with { IsRunning = false };
            }

            _distros.Add(new Distro(
                Guid.NewGuid(),
                newName,
                source.Version,
                IsDefault: false,
                IsRunning: false,
                BasePath: $@"C:\WSL\Demo\{newName}",
                DiskBytes: source.DiskBytes));
        }

        output?.Report($"[데모] '{newName}' 복제 완료.");
    }

    public async Task<string> BackupAsync(Distro distro, string folder, IProgress<string>? output = null)
    {
        string fileName = $"{distro.Name}-{DateTime.Now:yyyyMMdd-HHmmss}.tar";
        string fullPath = Path.Combine(folder, fileName);

        output?.Report($"[데모] '{distro.Name}' 종료 중...");
        await Task.Delay(500);
        output?.Report($"[데모] wsl --export {distro.Name} \"{fullPath}.partial\" --format tar");
        await Task.Delay(1000);
        output?.Report("[데모] 백업 파일 무결성 확인 및 이름 변경 중...");
        await Task.Delay(500);

        ThrowIfSimulatedFailure(distro.Name, $"'{distro.Name}' 백업에 실패했습니다.");

        lock (_gate)
        {
            int index = _distros.FindIndex(d => d.Id == distro.Id);
            if (index >= 0)
            {
                _distros[index] = _distros[index] with { IsRunning = false };
            }
        }

        output?.Report($"[데모] 백업 완료: {fullPath}");
        return fullPath;
    }

    public async Task DeleteAsync(Distro distro, string? backupFolder, IProgress<string>? output = null)
    {
        if (!string.IsNullOrWhiteSpace(backupFolder))
        {
            output?.Report($"[데모] 삭제 전 백업 시작: {backupFolder}");
            await Task.Delay(1000);
            ThrowIfSimulatedFailure(distro.Name, $"'{distro.Name}' 백업에 실패하여 삭제를 중단했습니다.");
            output?.Report("[데모] 백업 완료. 배포판 등록 해제를 진행합니다.");
            await Task.Delay(1000);
        }
        else
        {
            output?.Report($"[데모] wsl --unregister {distro.Name}");
            await Task.Delay(2000);
            ThrowIfSimulatedFailure(distro.Name, $"'{distro.Name}' 삭제에 실패했습니다.");
        }

        lock (_gate)
        {
            int index = _distros.FindIndex(d => d.Id == distro.Id);
            if (index >= 0)
            {
                bool wasDefault = _distros[index].IsDefault;
                _distros.RemoveAt(index);
                if (wasDefault && _distros.Count > 0)
                {
                    _distros[0] = _distros[0] with { IsDefault = true };
                }
            }
        }

        output?.Report($"[데모] '{distro.Name}' 삭제 완료.");
    }

    internal void MarkShutdownAndStart(Distro probe)
    {
        lock (_gate)
        {
            for (int i = 0; i < _distros.Count; i++)
            {
                _distros[i] = _distros[i] with { IsRunning = _distros[i].Id == probe.Id };
            }
        }
    }

    private static void ThrowIfSimulatedFailure(string name, string message)
    {
        if (name.StartsWith("fail", StringComparison.OrdinalIgnoreCase))
        {
            throw new WslException(
                message,
                $"wsl.exe: simulated error for '{name}' (0x80004005 E_FAIL)");
        }
    }
}

public sealed class DemoResourceService(DemoWslService? wslService = null) : IResourceService
{
    private readonly DemoWslService? _wslService = wslService;
    private readonly HostInfo _host = new(15.2, 8);
    private ResourceSettings _current = new(4, 4, null);

    public HostInfo GetHost() => _host;

    public ResourceSettings ReadCurrent() => _current;

    public IReadOnlyList<ResourcePreset> GetPresets(HostInfo host)
    {
        int maxMem = Math.Max(1, (int)Math.Floor(host.TotalMemoryGb) - 2);

        ResourcePreset Build(string name, double memRatio, double cpuRatio, bool recommended)
        {
            int mem = Math.Clamp((int)Math.Round(host.TotalMemoryGb * memRatio, MidpointRounding.AwayFromZero), 1, maxMem);
            int procs = Math.Clamp((int)Math.Floor(host.LogicalProcessors * cpuRatio), 1, Math.Max(1, host.LogicalProcessors));
            int swap = Math.Clamp((int)Math.Ceiling(mem * 0.25), 0, 64);
            return new ResourcePreset(name, new ResourceSettings(mem, procs, swap), recommended);
        }

        return
        [
            Build("절약", 0.25, 0.50, recommended: false),
            Build("권장", 0.40, 0.75, recommended: true),
            Build("성능", 0.50, 1.00, recommended: false),
        ];
    }

    public IReadOnlyList<string> Validate(ResourceSettings settings, HostInfo host)
    {
        var errors = new List<string>();
        int maxMem = Math.Max(1, (int)Math.Floor(host.TotalMemoryGb) - 2);

        if (settings.MemoryGb is int mem && (mem < 1 || mem > maxMem))
        {
            errors.Add($"메모리는 1 GB ~ {maxMem} GB 사이로 입력하세요.");
        }

        if (settings.Processors is int procs && (procs < 1 || procs > host.LogicalProcessors))
        {
            errors.Add($"CPU 코어는 1 ~ {host.LogicalProcessors} 사이로 입력하세요.");
        }

        if (settings.SwapGb is int swap && (swap < 0 || swap > 64))
        {
            errors.Add("스왑은 0 GB ~ 64 GB 사이로 입력하세요.");
        }

        return errors;
    }

    public void Save(ResourceSettings settings)
    {
        _current = settings;
    }

    public async Task<EffectiveResources> ApplyNowAsync(Distro probe)
    {
        await Task.Delay(2000);

        if (probe.Name.StartsWith("fail", StringComparison.OrdinalIgnoreCase))
        {
            throw new WslException(
                "리소스 적용 후 실제 값을 측정하지 못했습니다.",
                $"wsl.exe: simulated error while probing '{probe.Name}' (0x80004005 E_FAIL)");
        }

        _wslService?.MarkShutdownAndStart(probe);

        double targetMem = _current.MemoryGb ?? (_host.TotalMemoryGb * 0.5);
        double effectiveMem = Math.Round(targetMem * 0.96, 1, MidpointRounding.AwayFromZero);
        int effectiveProcs = _current.Processors ?? _host.LogicalProcessors;

        return new EffectiveResources(effectiveMem, effectiveProcs);
    }
}
