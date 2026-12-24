using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using WslManager.Core;

namespace WslManager.App;

public partial class DeleteDialog : Window
{
    private readonly Distro _distro;

    public DeleteDialog(Distro distro, string defaultBackupFolder)
    {
        _distro = distro ?? throw new ArgumentNullException(nameof(distro));
        InitializeComponent();

        DeleteHeaderTextBlock.Text = $"'{_distro.Name}' 배포판을 삭제하시겠습니까?";
        RunningNoticeTextBlock.Visibility = _distro.IsRunning ? Visibility.Visible : Visibility.Collapsed;
        ConfirmPromptTextBlock.Text = $"계속하려면 아래 입력란에 배포판 이름 '{_distro.Name}'을(를) 정확히 입력하세요. (대소문자 구분)";
        BackupFolderTextBox.Text = defaultBackupFolder;

        UpdateValidation();
    }

    public bool BackupBeforeDelete { get; private set; } = true;
    public string? BackupFolder { get; private set; }

    private void OnDialogLoaded(object sender, RoutedEventArgs e)
    {
        ConfirmNameTextBox.Focus();
    }

    private void OnBackupCheckChanged(object sender, RoutedEventArgs e)
    {
        UpdateValidation();
    }

    private void OnTextInputChanged(object sender, TextChangedEventArgs e)
    {
        UpdateValidation();
    }

    private void OnBrowseFolderClick(object sender, RoutedEventArgs e)
    {
        string current = BackupFolderTextBox.Text.Trim();
        string initialDir = Directory.Exists(current)
            ? current
            : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

        var dialog = new OpenFolderDialog
        {
            Title = "백업 저장 폴더 선택",
            InitialDirectory = initialDir,
            Multiselect = false,
        };

        if (dialog.ShowDialog(this) == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            BackupFolderTextBox.Text = dialog.FolderName;
            UpdateValidation();
        }
    }

    private void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        UpdateValidation();
        if (!DeleteButton.IsEnabled)
        {
            return;
        }

        BackupBeforeDelete = BackupCheckBox.IsChecked == true;
        BackupFolder = BackupBeforeDelete ? BackupFolderTextBox.Text.Trim() : null;
        DialogResult = true;
    }

    private void UpdateValidation()
    {
        if (DeleteButton is null || BackupCheckBox is null || BackupFolderTextBox is null || ConfirmNameTextBox is null)
        {
            return;
        }

        bool backupEnabled = BackupCheckBox.IsChecked == true;
        BackupFolderTextBox.IsEnabled = backupEnabled;
        BrowseFolderButton.IsEnabled = backupEnabled;

        bool folderValid = !backupEnabled || !string.IsNullOrWhiteSpace(BackupFolderTextBox.Text);
        if (!folderValid)
        {
            FolderErrorTextBlock.Text = "백업 저장 폴더를 선택하세요.";
            FolderErrorTextBlock.Visibility = Visibility.Visible;
        }
        else
        {
            FolderErrorTextBlock.Text = string.Empty;
            FolderErrorTextBlock.Visibility = Visibility.Collapsed;
        }

        string typed = ConfirmNameTextBox.Text;
        bool exactMatch = string.Equals(typed, _distro.Name, StringComparison.Ordinal);

        if (typed.Length > 0 && !exactMatch)
        {
            MismatchTextBlock.Text = "배포판 이름이 정확히 일치하지 않습니다. (대소문자 구분)";
            MismatchTextBlock.Visibility = Visibility.Visible;
        }
        else
        {
            MismatchTextBlock.Text = string.Empty;
            MismatchTextBlock.Visibility = Visibility.Collapsed;
        }

        DeleteButton.IsEnabled = folderValid && exactMatch;
    }
}
