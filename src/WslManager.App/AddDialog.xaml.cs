using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using WslManager.Core;

namespace WslManager.App;

public partial class AddDialog : Window
{
    private readonly IWslService _wslService;
    private readonly IReadOnlyList<string> _existingNames;
    private bool _isLoadingOnline;
    private bool _isInitializingOnlineSelection;
    private bool _isAutoUpdatingName;
    private bool _nameAutoSuggested;

    public AddDialog(IWslService wslService, IReadOnlyList<string> existingNames)
    {
        _wslService = wslService ?? throw new ArgumentNullException(nameof(wslService));
        _existingNames = existingNames ?? throw new ArgumentNullException(nameof(existingNames));
        InitializeComponent();
    }

    public bool IsOnlineMode { get; private set; } = true;
    public string SelectedOnlineName { get; private set; } = string.Empty;
    public string SelectedSourceFile { get; private set; } = string.Empty;
    public string DistroName { get; private set; } = string.Empty;

    private async void OnDialogLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await LoadOnlineDistrosAsync();
        }
        catch (Exception ex)
        {
            ShowOnlineLoadError(ex);
        }
    }

    private async void OnRetryOnlineClick(object sender, RoutedEventArgs e)
    {
        try
        {
            await LoadOnlineDistrosAsync();
        }
        catch (Exception ex)
        {
            ShowOnlineLoadError(ex);
        }
    }

    private async Task LoadOnlineDistrosAsync()
    {
        if (_isLoadingOnline)
        {
            return;
        }

        _isLoadingOnline = true;
        RetryOnlineButton.Visibility = Visibility.Collapsed;
        OnlineStatusTextBlock.Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");
        OnlineStatusTextBlock.Text = "온라인 배포판 목록을 불러오는 중...";
        OnlineListBox.IsEnabled = false;
        UpdateValidation();

        try
        {
            IReadOnlyList<OnlineDistro> list = await _wslService.ListOnlineAsync();
            OnlineListBox.ItemsSource = list;
            OnlineListBox.IsEnabled = true;

            if (list.Count == 0)
            {
                OnlineStatusTextBlock.Text = "설치 가능한 온라인 배포판이 없습니다.";
            }
            else
            {
                OnlineStatusTextBlock.Text = "설치할 배포판을 선택하세요.";
                _isInitializingOnlineSelection = true;
                try
                {
                    OnlineListBox.SelectedIndex = 0;
                }
                finally
                {
                    _isInitializingOnlineSelection = false;
                }
            }
        }
        catch (Exception ex)
        {
            ShowOnlineLoadError(ex);
        }
        finally
        {
            _isLoadingOnline = false;
            UpdateValidation();
        }
    }

    private void ShowOnlineLoadError(Exception ex)
    {
        OnlineListBox.IsEnabled = true;
        OnlineStatusTextBlock.Foreground = (System.Windows.Media.Brush)FindResource("DangerBrush");
        OnlineStatusTextBlock.Text = $"목록을 불러오지 못했습니다: {ex.Message}";
        RetryOnlineButton.Visibility = Visibility.Visible;
        UpdateValidation();
    }

    private void OnTabSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.Source, ModeTabControl) || ConfirmButton is null)
        {
            return;
        }

        ConfirmButton.Content = ModeTabControl.SelectedItem == OnlineTab ? "설치" : "가져오기";
        UpdateValidation();
    }

    private void OnOnlineSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (OnlineListBox.SelectedItem is OnlineDistro selected)
        {
            bool shouldUpdateName = !_isInitializingOnlineSelection
                || (ModeTabControl.SelectedItem == OnlineTab
                    && (string.IsNullOrWhiteSpace(DistroNameTextBox.Text) || _nameAutoSuggested));

            if (shouldUpdateName)
            {
                SetSuggestedName(DistroNameValidator.SuggestUniqueName(selected.Name, _existingNames));
            }
        }

        UpdateValidation();
    }

    private void OnBrowseFileClick(object sender, RoutedEventArgs e)
    {
        var openFileDialog = new OpenFileDialog
        {
            Title = "WSL 백업 파일 선택",
            Filter = "WSL 백업 파일 (*.tar;*.tar.gz;*.tar.xz;*.vhdx)|*.tar;*.tar.gz;*.tar.xz;*.vhdx|모든 파일 (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false,
        };

        if (openFileDialog.ShowDialog(this) != true)
        {
            return;
        }

        SourceFileTextBox.Text = openFileDialog.FileName;
        if (string.IsNullOrWhiteSpace(DistroNameTextBox.Text) || _nameAutoSuggested)
        {
            string seed = DistroNameValidator.ExtractBaseNameFromBackupPath(openFileDialog.FileName);
            SetSuggestedName(DistroNameValidator.SuggestUniqueName(seed, _existingNames));
        }

        UpdateValidation();
    }

    private void OnInputChanged(object sender, TextChangedEventArgs e)
    {
        if (ReferenceEquals(sender, DistroNameTextBox) && !_isAutoUpdatingName)
        {
            _nameAutoSuggested = false;
        }

        UpdateValidation();
    }

    private void OnConfirmClick(object sender, RoutedEventArgs e)
    {
        UpdateValidation();
        if (!ConfirmButton.IsEnabled)
        {
            return;
        }

        IsOnlineMode = ModeTabControl.SelectedItem == OnlineTab;
        DistroName = DistroNameTextBox.Text.Trim();

        if (IsOnlineMode)
        {
            if (OnlineListBox.SelectedItem is not OnlineDistro selected)
            {
                return;
            }

            SelectedOnlineName = selected.Name;
            SelectedSourceFile = string.Empty;
        }
        else
        {
            SelectedOnlineName = string.Empty;
            SelectedSourceFile = SourceFileTextBox.Text.Trim();
        }

        DialogResult = true;
    }

    private void SetSuggestedName(string suggested)
    {
        _isAutoUpdatingName = true;
        try
        {
            DistroNameTextBox.Text = suggested;
            _nameAutoSuggested = true;
        }
        finally
        {
            _isAutoUpdatingName = false;
        }
    }

    private void UpdateValidation()
    {
        if (ConfirmButton is null || DistroNameTextBox is null || ModeTabControl is null)
        {
            return;
        }

        string? nameError = DistroNameValidator.Validate(DistroNameTextBox.Text, _existingNames);
        if (nameError is not null)
        {
            NameErrorTextBlock.Text = nameError;
            NameErrorTextBlock.Visibility = Visibility.Visible;
        }
        else
        {
            NameErrorTextBlock.Text = string.Empty;
            NameErrorTextBlock.Visibility = Visibility.Collapsed;
        }

        bool isOnline = ModeTabControl.SelectedItem == OnlineTab;
        bool sourceValid;

        if (isOnline)
        {
            FileErrorTextBlock.Text = string.Empty;
            FileErrorTextBlock.Visibility = Visibility.Collapsed;
            sourceValid = !_isLoadingOnline && OnlineListBox.SelectedItem is OnlineDistro;
        }
        else
        {
            string filePath = SourceFileTextBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(filePath))
            {
                FileErrorTextBlock.Text = "백업 파일을 선택하세요.";
                FileErrorTextBlock.Visibility = Visibility.Visible;
                sourceValid = false;
            }
            else if (!File.Exists(filePath))
            {
                FileErrorTextBlock.Text = "선택한 파일을 찾을 수 없습니다.";
                FileErrorTextBlock.Visibility = Visibility.Visible;
                sourceValid = false;
            }
            else
            {
                FileErrorTextBlock.Text = string.Empty;
                FileErrorTextBlock.Visibility = Visibility.Collapsed;
                sourceValid = true;
            }
        }

        ConfirmButton.IsEnabled = nameError is null && sourceValid;
    }
}
