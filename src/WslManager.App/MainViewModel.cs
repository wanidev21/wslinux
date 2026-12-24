using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using WslManager.Core;

namespace WslManager.App;

public sealed class DistroItemViewModel(Distro model, MainViewModel parent) : INotifyPropertyChanged
{
    private readonly MainViewModel _parent = parent;
    private DistroNetwork? _network;
    private bool _networkChecked;
    private int _networkRequest;

    public Distro Model { get; } = model;

    public string Name => Model.Name;
    public bool IsDefault => Model.IsDefault;
    public bool IsRunning => Model.IsRunning;
    public string VersionText => $"WSL{Model.Version}";
    public string StatusText => Model.IsRunning ? "● 실행 중" : "○ 정지";
    public string DiskSizeText => FormatDiskSize(Model.DiskBytes);
    public string BasePath => Model.BasePath;

    public bool CanOperate => !_parent.IsBusy;
    public bool CanTerminate => Model.IsRunning && !_parent.IsBusy;

    public bool ShowNetwork => Model.IsRunning && _networkChecked;
    public bool HasIp => _network is not null;
    public string? Ip => _network?.Ip;
    public string NetworkText => _network is null ? "IP 확인 불가" : $"IP {_network.Ip}";
    public string ReachText => _network?.Reach switch
    {
        NetworkReach.ThisPcOnly => "· 이 PC에서만 접속 가능",
        NetworkReach.SameNetwork => "· 같은 네트워크에서 접속 가능 (방화벽 허용 필요)",
        _ => string.Empty,
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>새 결과가 올 때까지 이전 값을 유지한다. 조회가 겹치면 마지막에 시작한 결과만 쓴다.</summary>
    internal async Task LoadNetworkAsync()
    {
        int request = ++_networkRequest;
        DistroNetwork? network = await _parent.WslService.GetNetworkAsync(Model);
        if (request != _networkRequest)
        {
            return;
        }

        _network = network;
        _networkChecked = true;
        foreach (string name in new[] { nameof(ShowNetwork), nameof(HasIp), nameof(Ip), nameof(NetworkText), nameof(ReachText) })
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    /// <summary>목록을 다시 만들 때 IP 줄이 잠깐 사라져 버튼이 밀리지 않게 한다.</summary>
    internal void KeepNetworkFrom(DistroItemViewModel previous)
    {
        if (previous.IsRunning && IsRunning)
        {
            _network = previous._network;
            _networkChecked = previous._networkChecked;
        }
    }

    internal void NotifyBusyChanged()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanOperate)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CanTerminate)));
    }

    public static string FormatDiskSize(long bytes)
    {
        double gb = Math.Max(0, bytes) / (1024.0 * 1024.0 * 1024.0);
        return string.Create(CultureInfo.InvariantCulture, $"{gb:0.0} GB");
    }
}

public sealed class MainViewModel : INotifyPropertyChanged
{
    private const int MaxLogLines = 500;

    private readonly SemaphoreSlim _loadLock = new(1, 1);
    private readonly Queue<string> _logLines = new(MaxLogLines);

    private Task _networkLookups = Task.CompletedTask;
    private bool _isBusy;
    private bool _isRefreshing;
    private bool _hasLoaded;
    private string _statusText = "준비됨";
    private string _logText = string.Empty;

    public MainViewModel(IWslService wsl, IResourceService resources)
    {
        WslService = wsl ?? throw new ArgumentNullException(nameof(wsl));
        ResourceService = resources ?? throw new ArgumentNullException(nameof(resources));

        RefreshCommand = new AsyncRelayCommand(
            () => RefreshAsync(silent: false),
            () => CanRefresh,
            ex => ReportError("목록을 불러오지 못했습니다.", ex));

        ClearLogCommand = new RelayCommand(ClearLog, () => HasLogs);
    }

    public IWslService WslService { get; }
    public IResourceService ResourceService { get; }

    public ObservableCollection<DistroItemViewModel> Distros { get; } = [];

    public AsyncRelayCommand RefreshCommand { get; }
    public RelayCommand ClearLogCommand { get; }

    public event PropertyChangedEventHandler? PropertyChanged;
    public event Action<string, string>? ErrorOccurred;
    public event Action? LogUpdated;

    public static string DefaultBackupFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "WSL-Backups");

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (_isBusy == value)
            {
                return;
            }

            _isBusy = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsNotBusy));
            OnPropertyChanged(nameof(CanRefresh));
            RefreshCommand.RaiseCanExecuteChanged();
            foreach (DistroItemViewModel item in Distros)
            {
                item.NotifyBusyChanged();
            }
        }
    }

    public bool IsNotBusy => !IsBusy;

    public bool IsRefreshing
    {
        get => _isRefreshing;
        private set
        {
            if (_isRefreshing == value)
            {
                return;
            }

            _isRefreshing = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanRefresh));
            RefreshCommand.RaiseCanExecuteChanged();
        }
    }

    public bool CanRefresh => !IsBusy && !IsRefreshing;

    public bool ShowEmptyState => _hasLoaded && Distros.Count == 0;

    public string SummaryText
    {
        get
        {
            if (!_hasLoaded)
            {
                return "불러오는 중...";
            }

            if (Distros.Count == 0)
            {
                return "배포판 없음";
            }

            int runningCount = Distros.Count(d => d.IsRunning);
            return $"총 {Distros.Count}개 · 실행 중 {runningCount}개";
        }
    }

    public string StatusText
    {
        get => _statusText;
        private set
        {
            if (_statusText == value)
            {
                return;
            }

            _statusText = value;
            OnPropertyChanged();
        }
    }

    public string LogText
    {
        get => _logText;
        private set
        {
            if (_logText == value)
            {
                return;
            }

            _logText = value;
            OnPropertyChanged();
        }
    }

    public bool HasLogs => _logLines.Count > 0;

    public IReadOnlyList<string> GetExistingDistroNames() =>
        Distros.Select(d => d.Name).ToList();

    public IReadOnlyList<Distro> GetRunningDistros() =>
        Distros.Where(d => d.IsRunning).Select(d => d.Model).ToList();

    public Distro? GetProbeDistro() =>
        Distros.Where(d => d.Model.Version == 2).OrderByDescending(d => d.IsDefault).FirstOrDefault()?.Model;

    /// <summary>종료가 따르는 작업 직전에 쓴다. 화면의 목록은 오래됐을 수 있다.</summary>
    public async Task<Distro> GetLatestAsync(Distro distro) =>
        (await WslService.ListAsync()).FirstOrDefault(d => d.Id == distro.Id)
        ?? throw new WslException($"'{distro.Name}' 배포판을 찾을 수 없습니다. 목록을 새로고침하세요.");

    public async Task RefreshAsync(bool silent = false)
    {
        if (IsBusy || IsRefreshing)
        {
            return;
        }

        IsRefreshing = true;
        try
        {
            if (!silent)
            {
                StatusText = "목록을 불러오는 중...";
            }

            await LoadDistrosCoreAsync();

            if (!silent)
            {
                StatusText = "준비됨";
            }
        }
        catch (Exception ex)
        {
            if (!silent)
            {
                StatusText = "목록 불러오기 실패";
            }

            ReportError("배포판 목록을 불러오지 못했습니다.", ex);
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    public bool OpenTerminal(Distro distro)
    {
        if (IsBusy)
        {
            return false;
        }

        try
        {
            AppendLog($"[{DateTime.Now:HH:mm:ss}] '{distro.Name}' 터미널 열기");
            WslService.OpenTerminal(distro);
            StatusText = $"'{distro.Name}' 터미널을 열었습니다.";
            return true;
        }
        catch (Exception ex)
        {
            ReportError($"'{distro.Name}' 터미널을 열지 못했습니다.", ex);
            return false;
        }
    }

    public Task<bool> TerminateAsync(Distro distro) =>
        RunBusyOperationAsync(
            $"'{distro.Name}' 종료 중...",
            $"'{distro.Name}' 종료에 실패했습니다.",
            async _ =>
            {
                await WslService.TerminateAsync(distro);
                AppendLog($"[{DateTime.Now:HH:mm:ss}] '{distro.Name}' 종료 완료");
            });

    public Task<bool> InstallAsync(string onlineName, string newName) =>
        RunBusyOperationAsync(
            $"'{newName}' ({onlineName}) 설치 중...",
            $"'{newName}' 설치에 실패했습니다.",
            progress => WslService.InstallAsync(onlineName, newName, progress));

    public Task<bool> ImportAsync(string newName, string sourceFile) =>
        RunBusyOperationAsync(
            $"'{newName}' 백업 파일 가져오는 중...",
            $"'{newName}' 가져오기에 실패했습니다.",
            progress => WslService.ImportAsync(newName, sourceFile, progress));

    public Task<bool> CloneAsync(Distro source, string newName) =>
        RunBusyOperationAsync(
            $"'{source.Name}' → '{newName}' 복제 중...",
            $"'{source.Name}' 복제에 실패했습니다.",
            progress => WslService.CloneAsync(source, newName, progress));

    public async Task<string?> BackupAsync(Distro distro, string folder)
    {
        string? backupPath = null;
        bool ok = await RunBusyOperationAsync(
            $"'{distro.Name}' 백업 중...",
            $"'{distro.Name}' 백업에 실패했습니다.",
            async progress =>
            {
                backupPath = await WslService.BackupAsync(distro, folder, progress);
            });

        return ok ? backupPath : null;
    }

    public Task<bool> DeleteAsync(Distro distro, string? backupFolder)
    {
        string status = string.IsNullOrWhiteSpace(backupFolder)
            ? $"'{distro.Name}' 삭제 중..."
            : $"'{distro.Name}' 백업 후 삭제 중...";

        return RunBusyOperationAsync(
            status,
            $"'{distro.Name}' 삭제에 실패했습니다.",
            progress => WslService.DeleteAsync(distro, backupFolder, progress));
    }

    public void NotifyIpCopied(string ip) => StatusText = $"IP를 복사했습니다: {ip}";

    public void AppendLog(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        string[] lines = text.Split(["\r\n", "\n", "\r"], StringSplitOptions.None);
        bool added = false;
        foreach (string line in lines)
        {
            if (lines.Length > 1 && line.Length == 0)
            {
                continue;
            }

            if (_logLines.Count >= MaxLogLines)
            {
                _logLines.Dequeue();
            }

            _logLines.Enqueue(line);
            added = true;
        }

        if (!added)
        {
            return;
        }

        LogText = string.Join(Environment.NewLine, _logLines);
        OnPropertyChanged(nameof(HasLogs));
        ClearLogCommand.RaiseCanExecuteChanged();
        LogUpdated?.Invoke();
    }

    public void ClearLog()
    {
        if (_logLines.Count == 0)
        {
            return;
        }

        _logLines.Clear();
        LogText = string.Empty;
        OnPropertyChanged(nameof(HasLogs));
        ClearLogCommand.RaiseCanExecuteChanged();
    }

    public static string FormatExceptionMessage(Exception ex)
    {
        if (ex is WslException wslEx)
        {
            if (string.IsNullOrWhiteSpace(wslEx.Detail))
            {
                return wslEx.Message;
            }

            return $"{wslEx.Message}{Environment.NewLine}{Environment.NewLine}[상세 내용]{Environment.NewLine}{wslEx.Detail}";
        }

        return ex.Message;
    }

    private async Task<bool> RunBusyOperationAsync(
        string busyStatus,
        string errorTitle,
        Func<IProgress<string>, Task> operation)
    {
        if (IsBusy)
        {
            return false;
        }

        IsBusy = true;
        StatusText = busyStatus;
        AppendLog($"[{DateTime.Now:HH:mm:ss}] {busyStatus}");

        var progress = new Progress<string>(line => AppendLog(line));
        bool succeeded = false;

        try
        {
            await WaitForNetworkLookupsAsync();
            await operation(progress);
            succeeded = true;
        }
        catch (Exception ex)
        {
            ReportError(errorTitle, ex);
        }
        finally
        {
            try
            {
                await LoadDistrosCoreAsync();
            }
            catch (Exception refreshEx)
            {
                ReportError("목록을 다시 불러오지 못했습니다.", refreshEx);
            }

            IsBusy = false;
            StatusText = succeeded ? "완료" : "오류 발생";
        }

        return succeeded;
    }

    /// <summary>작업이 종료한 배포판을 진행 중이던 IP 조회가 다시 켜지 않게 한다.</summary>
    private async Task WaitForNetworkLookupsAsync()
    {
        // 진행 중인 목록 새로고침이 곧 조회를 시작할 수 있으므로 그것부터 끝낸다.
        await _loadLock.WaitAsync();
        _loadLock.Release();
        await _networkLookups;
    }

    private async Task LoadDistrosCoreAsync()
    {
        await _loadLock.WaitAsync();
        try
        {
            IReadOnlyList<Distro> list = await WslService.ListAsync();

            // 바뀐 것이 없으면 다시 그리지 않는다. 누르고 있던 버튼이 사라져 클릭이 무시되기 때문이다.
            if (!Distros.Select(d => d.Model).SequenceEqual(list))
            {
                Dictionary<Guid, DistroItemViewModel> previous = Distros.ToDictionary(d => d.Model.Id);
                Distros.Clear();
                foreach (Distro distro in list)
                {
                    var item = new DistroItemViewModel(distro, this);
                    if (previous.TryGetValue(distro.Id, out DistroItemViewModel? old))
                    {
                        item.KeepNetworkFrom(old);
                    }

                    Distros.Add(item);
                }
            }

            // 기다리지 않는다. 목록이 IP 조회 때문에 늦어지면 안 된다.
            _networkLookups = Task.WhenAll(
                Distros.Where(d => d.IsRunning).Select(d => d.LoadNetworkAsync()).Prepend(_networkLookups).ToList());

            _hasLoaded = true;
            OnPropertyChanged(nameof(ShowEmptyState));
            OnPropertyChanged(nameof(SummaryText));
        }
        finally
        {
            _loadLock.Release();
        }
    }

    private void ReportError(string title, Exception ex)
    {
        string formatted = FormatExceptionMessage(ex);
        AppendLog($"[오류] {formatted}");
        ErrorOccurred?.Invoke(title, formatted);
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
