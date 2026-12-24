using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Win32;
using WslManager.Core;

namespace WslManager.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private bool _suppressActivationRefresh;

    public MainWindow(MainViewModel viewModel, bool isDemo = false)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        InitializeComponent();

        string windowTitle = isDemo ? "WSL Manager (데모)" : "WSL Manager";
        Title = windowTitle;
        HeaderTitleTextBlock.Text = windowTitle;

        DataContext = _viewModel;
        _viewModel.ErrorOccurred += OnViewModelErrorOccurred;
        _viewModel.LogUpdated += OnViewModelLogUpdated;
    }

    private async void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await _viewModel.RefreshAsync(silent: false);
        }
        catch (Exception ex)
        {
            ShowError("목록 불러오기 오류", MainViewModel.FormatExceptionMessage(ex));
        }
    }

    private async void OnWindowActivated(object? sender, EventArgs e)
    {
        if (_suppressActivationRefresh || _viewModel.IsBusy)
        {
            return;
        }

        try
        {
            await _viewModel.RefreshAsync(silent: true);
        }
        catch (Exception ex)
        {
            ShowError("목록 새로고침 오류", MainViewModel.FormatExceptionMessage(ex));
        }
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_viewModel.IsBusy)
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

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _viewModel.ErrorOccurred -= OnViewModelErrorOccurred;
        _viewModel.LogUpdated -= OnViewModelLogUpdated;
    }

    private async void OnAddClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel.IsBusy)
        {
            return;
        }

        try
        {
            var dialog = new AddDialog(_viewModel.WslService, _viewModel.GetExistingDistroNames())
            {
                Owner = this,
            };

            bool? result;
            _suppressActivationRefresh = true;
            try
            {
                result = dialog.ShowDialog();
            }
            finally
            {
                _suppressActivationRefresh = false;
            }

            if (result != true)
            {
                return;
            }

            if (dialog.IsOnlineMode)
            {
                bool installed = await _viewModel.InstallAsync(dialog.SelectedOnlineName, dialog.DistroName);
                if (installed)
                {
                    ShowInfo("설치 완료", $"'{dialog.DistroName}' 설치가 완료되었습니다.\n터미널을 열어 리눅스 계정을 만드세요.");
                }
            }
            else
            {
                bool imported = await _viewModel.ImportAsync(dialog.DistroName, dialog.SelectedSourceFile);
                if (imported)
                {
                    ShowInfo("가져오기 완료", $"'{dialog.DistroName}' 배포판을 가져왔습니다.\n기본 사용자가 root일 수 있습니다. 바꾸려면 PowerShell에서 실행하세요:\nwsl --manage {dialog.DistroName} --set-default-user <사용자>");
                }
            }
        }
        catch (Exception ex)
        {
            ShowError("추가 오류", MainViewModel.FormatExceptionMessage(ex));
        }
    }

    private async void OnResourceClick(object sender, RoutedEventArgs e)
    {
        if (_viewModel.IsBusy)
        {
            return;
        }

        try
        {
            var dialog = new ResourceDialog(
                _viewModel.ResourceService,
                async () => (await _viewModel.WslService.ListAsync()).Where(d => d.IsRunning).ToList(),
                _viewModel.GetProbeDistro())
            {
                Owner = this,
            };

            _suppressActivationRefresh = true;
            try
            {
                dialog.ShowDialog();
            }
            finally
            {
                _suppressActivationRefresh = false;
            }

            if (dialog.AppliedNow)
            {
                await _viewModel.RefreshAsync(silent: true);
            }
        }
        catch (Exception ex)
        {
            ShowError("리소스 설정 오류", MainViewModel.FormatExceptionMessage(ex));
        }
    }

    private async void OnOpenTerminalClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: DistroItemViewModel item } || _viewModel.IsBusy)
        {
            return;
        }

        try
        {
            if (_viewModel.OpenTerminal(item.Model))
            {
                await _viewModel.RefreshAsync(silent: true);
            }
        }
        catch (Exception ex)
        {
            ShowError("터미널 열기 오류", MainViewModel.FormatExceptionMessage(ex));
        }
    }

    private void OnCopyIpClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: DistroItemViewModel { Ip: { } ip } })
        {
            return;
        }

        try
        {
            Clipboard.SetText(ip);
            _viewModel.NotifyIpCopied(ip);
        }
        catch (ExternalException ex)
        {
            // 다른 프로그램이 클립보드를 잡고 있으면 실패한다.
            ShowError("복사 오류", $"IP를 복사하지 못했습니다.\n{ex.Message}");
        }
    }

    private async void OnTerminateClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: DistroItemViewModel item } || _viewModel.IsBusy)
        {
            return;
        }

        try
        {
            await _viewModel.TerminateAsync(item.Model);
        }
        catch (Exception ex)
        {
            ShowError("종료 오류", MainViewModel.FormatExceptionMessage(ex));
        }
    }

    private async void OnCloneClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: DistroItemViewModel item } || _viewModel.IsBusy)
        {
            return;
        }

        try
        {
            var dialog = new CloneDialog(item.Model, _viewModel.GetExistingDistroNames())
            {
                Owner = this,
            };

            bool? result;
            _suppressActivationRefresh = true;
            try
            {
                result = dialog.ShowDialog();
            }
            finally
            {
                _suppressActivationRefresh = false;
            }

            if (result != true)
            {
                return;
            }

            Distro latest = await _viewModel.GetLatestAsync(item.Model);
            if (latest.IsRunning && !ConfirmTerminateBeforeAction(latest.Name, "복제"))
            {
                return;
            }

            bool cloned = await _viewModel.CloneAsync(latest, dialog.NewDistroName);
            if (cloned)
            {
                ShowInfo("복제 완료", $"'{item.Name}' 배포판을 '{dialog.NewDistroName}'(으)로 복제했습니다.");
            }
        }
        catch (Exception ex)
        {
            ShowError("복제 오류", MainViewModel.FormatExceptionMessage(ex));
        }
    }

    private async void OnBackupClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: DistroItemViewModel item } || _viewModel.IsBusy)
        {
            return;
        }

        try
        {
            Distro latest = await _viewModel.GetLatestAsync(item.Model);
            if (latest.IsRunning && !ConfirmTerminateBeforeAction(latest.Name, "백업"))
            {
                return;
            }

            string defaultFolder = MainViewModel.DefaultBackupFolder;
            string initialDirectory = Directory.Exists(defaultFolder)
                ? defaultFolder
                : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

            var folderDialog = new OpenFolderDialog
            {
                Title = $"'{item.Name}' 백업 저장 폴더 선택",
                InitialDirectory = initialDirectory,
                Multiselect = false,
            };

            bool? picked;
            _suppressActivationRefresh = true;
            try
            {
                picked = folderDialog.ShowDialog(this);
            }
            finally
            {
                _suppressActivationRefresh = false;
            }

            if (picked != true || string.IsNullOrWhiteSpace(folderDialog.FolderName))
            {
                return;
            }

            string? savedPath = await _viewModel.BackupAsync(latest, folderDialog.FolderName);
            if (!string.IsNullOrWhiteSpace(savedPath))
            {
                ShowInfo("백업 완료", $"백업이 완료되었습니다.\n저장 위치: {savedPath}");
            }
        }
        catch (Exception ex)
        {
            ShowError("백업 오류", MainViewModel.FormatExceptionMessage(ex));
        }
    }

    private async void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: DistroItemViewModel item } || _viewModel.IsBusy)
        {
            return;
        }

        try
        {
            var dialog = new DeleteDialog(item.Model, MainViewModel.DefaultBackupFolder)
            {
                Owner = this,
            };

            bool? result;
            _suppressActivationRefresh = true;
            try
            {
                result = dialog.ShowDialog();
            }
            finally
            {
                _suppressActivationRefresh = false;
            }

            if (result != true)
            {
                return;
            }

            Distro latest = await _viewModel.GetLatestAsync(item.Model);
            if (latest.IsRunning && !ConfirmTerminateBeforeAction(latest.Name, "삭제"))
            {
                return;
            }

            bool deleted = await _viewModel.DeleteAsync(
                latest,
                dialog.BackupBeforeDelete ? dialog.BackupFolder : null);

            if (deleted)
            {
                ShowInfo("삭제 완료", $"'{item.Name}' 배포판을 삭제했습니다.");
            }
        }
        catch (Exception ex)
        {
            ShowError("삭제 오류", MainViewModel.FormatExceptionMessage(ex));
        }
    }

    private bool ConfirmTerminateBeforeAction(string distroName, string actionName)
    {
        _suppressActivationRefresh = true;
        try
        {
            MessageBoxResult answer = MessageBox.Show(
                this,
                $"'{distroName}' 배포판이 현재 실행 중입니다.\n{actionName} 작업을 시작하기 전에 배포판이 종료됩니다.\n계속하시겠습니까?",
                "배포판 종료 확인",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            return answer == MessageBoxResult.Yes;
        }
        finally
        {
            _suppressActivationRefresh = false;
        }
    }

    private void OnViewModelErrorOccurred(string title, string message)
    {
        ShowError(title, message);
    }

    private void OnViewModelLogUpdated()
    {
        LogTextBox.ScrollToEnd();
    }

    private void ShowError(string title, string message)
    {
        _suppressActivationRefresh = true;
        try
        {
            MessageBox.Show(
                this,
                message,
                title,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            _suppressActivationRefresh = false;
        }
    }

    private void ShowInfo(string title, string message)
    {
        _suppressActivationRefresh = true;
        try
        {
            MessageBox.Show(
                this,
                message,
                title,
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        finally
        {
            _suppressActivationRefresh = false;
        }
    }
}
