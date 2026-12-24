using System.ComponentModel;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using WslManager.Core;

namespace WslManager.App;

public sealed class ResourcePresetItem(ResourcePreset preset)
{
    public ResourcePreset Preset { get; } = preset;
    public string Name => Preset.Name;
    public bool Recommended => Preset.Recommended;

    public string Summary =>
        $"메모리 {ResourceDialog.FormatGb(Preset.Settings.MemoryGb)}\n" +
        $"코어 {ResourceDialog.FormatCores(Preset.Settings.Processors)}\n" +
        $"스왑 {ResourceDialog.FormatGb(Preset.Settings.SwapGb)}";
}

public partial class ResourceDialog : Window
{
    private readonly IResourceService _resourceService;
    private readonly Func<Task<IReadOnlyList<Distro>>> _getRunningDistros;
    private readonly Distro? _probeDistro;
    private readonly HostInfo _host;
    private bool _isBusy;
    private bool _isValid;
    private ResourceSettings _parsedSettings = new(null, null, null);

    public ResourceDialog(
        IResourceService resourceService,
        Func<Task<IReadOnlyList<Distro>>> getRunningDistros,
        Distro? probeDistro)
    {
        _resourceService = resourceService ?? throw new ArgumentNullException(nameof(resourceService));
        _getRunningDistros = getRunningDistros ?? throw new ArgumentNullException(nameof(getRunningDistros));
        _probeDistro = probeDistro;
        _host = _resourceService.GetHost();

        InitializeComponent();

        ResourceSettings current = _resourceService.ReadCurrent();
        IReadOnlyList<ResourcePreset> presets = _resourceService.GetPresets(_host);

        int maxMem = Math.Max(1, (int)Math.Floor(_host.TotalMemoryGb) - 2);
        HostInfoTextBlock.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"내 PC 사양: 메모리 {_host.TotalMemoryGb:0.0} GB / 논리 코어 {_host.LogicalProcessors}개");
        UpdateCurrentSettingsDisplay(current);

        MemoryRangeTextBlock.Text = $"1 ~ {maxMem} GB (빈 칸: WSL 기본값)";
        ProcessorsRangeTextBlock.Text = $"1 ~ {_host.LogicalProcessors}개 (빈 칸: WSL 기본값)";

        PresetsItemsControl.ItemsSource = presets.Select(p => new ResourcePresetItem(p)).ToList();

        ApplySettingsToInputs(current);
        NoProbeNoteTextBlock.Visibility = _probeDistro is null ? Visibility.Visible : Visibility.Collapsed;

        UpdateValidationAndButtons();
    }

    public bool IsBusy => _isBusy;
    public bool AppliedNow { get; private set; }

    public static string FormatGb(int? value) => value.HasValue ? $"{value.Value} GB" : "WSL 기본값";

    public static string FormatCores(int? value) => value.HasValue ? $"{value.Value}개" : "WSL 기본값";

    private void OnPresetClick(object sender, RoutedEventArgs e)
    {
        if (_isBusy || sender is not FrameworkElement { DataContext: ResourcePresetItem item })
        {
            return;
        }

        ApplySettingsToInputs(item.Preset.Settings);
        UpdateValidationAndButtons();
    }

    private void OnSettingTextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateValidationAndButtons();
    }

    private void OnSaveOnlyClick(object sender, RoutedEventArgs e)
    {
        if (_isBusy)
        {
            return;
        }

        UpdateValidationAndButtons();
        if (!_isValid)
        {
            return;
        }

        try
        {
            _resourceService.Save(_parsedSettings);
            UpdateCurrentSettingsDisplay(_parsedSettings);
            MessageBox.Show(
                this,
                "설정을 .wslconfig에 저장했습니다.\n다음에 WSL을 재시작하면 적용됩니다.",
                "저장 완료",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                MainViewModel.FormatExceptionMessage(ex),
                "저장 오류",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void OnSaveAndApplyClick(object sender, RoutedEventArgs e)
    {
        bool saved = false;
        if (_isBusy || _probeDistro is null)
        {
            return;
        }

        try
        {
            UpdateValidationAndButtons();
            if (!_isValid)
            {
                return;
            }

            SetBusy(true);
            if (!ConfirmShutdownAndApply(await _getRunningDistros()))
            {
                return;
            }

            EffectiveResultBorder.Visibility = Visibility.Collapsed;

            _resourceService.Save(_parsedSettings);
            UpdateCurrentSettingsDisplay(_parsedSettings);

            saved = true;
            EffectiveResources effective = await _resourceService.ApplyNowAsync(_probeDistro);
            AppliedNow = true;

            string resultSummary = string.Create(
                CultureInfo.InvariantCulture,
                $"실제 측정값 ({_probeDistro.Name}): 메모리 {effective.MemoryGb:0.0} GB / 코어 {effective.Processors}개");

            bool matches = Matches(_parsedSettings, effective);
            string headline = matches ? "적용 완료" : "저장했지만 실제 값이 설정과 다릅니다";
            EffectiveResultTextBlock.Text = $"{headline} · {resultSummary}";
            EffectiveResultBorder.Visibility = Visibility.Visible;

            MessageBox.Show(
                this,
                $"{headline}.\n{resultSummary}",
                matches ? "적용 완료" : "확인 필요",
                MessageBoxButton.OK,
                matches ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                (saved ? "설정은 저장했지만 적용을 확인하지 못했습니다.\n\n" : "") + MainViewModel.FormatExceptionMessage(ex),
                "리소스 적용 오류",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    /// <summary>리눅스가 보는 메모리는 커널 몫만큼 작다. 15%까지는 같은 값으로 본다.</summary>
    private static bool Matches(ResourceSettings wanted, EffectiveResources actual) =>
        (wanted.Processors is not int cores || cores == actual.Processors)
        && (wanted.MemoryGb is not int gb || (actual.MemoryGb <= gb * 1.01 && actual.MemoryGb >= gb * 0.85));

    private void OnDialogClosing(object? sender, CancelEventArgs e)
    {
        if (_isBusy)
        {
            e.Cancel = true;
            MessageBox.Show(
                this,
                "작업이 끝난 뒤 닫을 수 있습니다.",
                Title,
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private bool ConfirmShutdownAndApply(IReadOnlyList<Distro> running)
    {
        var sb = new StringBuilder();
        if (running.Count > 0)
        {
            sb.AppendLine("현재 실행 중인 배포판:");
            foreach (Distro distro in running)
            {
                sb.AppendLine($"  • {distro.Name}");
            }

            sb.AppendLine();
        }
        else
        {
            sb.AppendLine("현재 실행 중인 배포판은 없지만 WSL2 가상 머신이 종료 후 다시 시작됩니다.");
            sb.AppendLine();
        }

        sb.AppendLine("설정을 저장하고 WSL 전체를 종료(wsl --shutdown)한 뒤 다시 시작합니다.");
        sb.AppendLine("Docker Desktop 등 WSL2를 사용하는 다른 프로그램도 함께 멈춥니다.");
        sb.AppendLine();
        sb.Append("계속하시겠습니까?");

        MessageBoxResult answer = MessageBox.Show(
            this,
            sb.ToString(),
            "WSL 종료 및 적용 확인",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);

        return answer == MessageBoxResult.Yes;
    }

    private void ApplySettingsToInputs(ResourceSettings settings)
    {
        MemoryTextBox.Text = settings.MemoryGb?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        ProcessorsTextBox.Text = settings.Processors?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        SwapTextBox.Text = settings.SwapGb?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private void UpdateCurrentSettingsDisplay(ResourceSettings current)
    {
        CurrentSettingsTextBlock.Text =
            $"현재 .wslconfig: 메모리 {FormatGb(current.MemoryGb)} / 코어 {FormatCores(current.Processors)} / 스왑 {FormatGb(current.SwapGb)}";
    }

    private void SetBusy(bool busy)
    {
        _isBusy = busy;
        BusyPanel.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        PresetsItemsControl.IsEnabled = !busy;
        PresetsItemsControl.Opacity = busy ? 0.6 : 1.0;
        MemoryTextBox.IsEnabled = !busy;
        ProcessorsTextBox.IsEnabled = !busy;
        SwapTextBox.IsEnabled = !busy;
        CloseButton.IsEnabled = !busy;
        UpdateValidationAndButtons();
    }

    private void UpdateValidationAndButtons()
    {
        if (SaveOnlyButton is null || SaveAndApplyButton is null || MemoryTextBox is null || ProcessorsTextBox is null || SwapTextBox is null)
        {
            return;
        }

        var errors = new List<string>();

        int? mem = ParseOptionalInt(MemoryTextBox.Text, "메모리", errors);
        int? procs = ParseOptionalInt(ProcessorsTextBox.Text, "CPU 코어 수", errors);
        int? swap = ParseOptionalInt(SwapTextBox.Text, "스왑", errors);

        var candidate = new ResourceSettings(mem, procs, swap);
        IReadOnlyList<string> serviceErrors = _resourceService.Validate(candidate, _host);
        errors.AddRange(serviceErrors);

        _parsedSettings = candidate;
        _isValid = errors.Count == 0;

        if (errors.Count > 0)
        {
            ValidationErrorTextBlock.Text = string.Join(Environment.NewLine, errors);
            ValidationErrorBorder.Visibility = Visibility.Visible;
        }
        else
        {
            ValidationErrorTextBlock.Text = string.Empty;
            ValidationErrorBorder.Visibility = Visibility.Collapsed;
        }

        SaveOnlyButton.IsEnabled = !_isBusy && _isValid;
        SaveAndApplyButton.IsEnabled = !_isBusy && _isValid && _probeDistro is not null;
    }

    private static int? ParseOptionalInt(string? raw, string label, List<string> errors)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        if (int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
        {
            return value;
        }

        errors.Add($"{label}은(는) 정수로 입력하거나 비워 두세요.");
        return null;
    }
}
