using System.Windows;
using System.Windows.Controls;
using WslManager.Core;

namespace WslManager.App;

public partial class CloneDialog : Window
{
    private readonly IReadOnlyList<string> _existingNames;

    public CloneDialog(Distro source, IReadOnlyList<string> existingNames)
    {
        ArgumentNullException.ThrowIfNull(source);
        _existingNames = existingNames ?? throw new ArgumentNullException(nameof(existingNames));

        InitializeComponent();

        string diskSize = DistroItemViewModel.FormatDiskSize(source.DiskBytes);
        SourceInfoTextBlock.Text = $"{source.Name} (WSL{source.Version}, {diskSize})";
        RunningWarningBorder.Visibility = source.IsRunning ? Visibility.Visible : Visibility.Collapsed;

        NewNameTextBox.Text = DistroNameValidator.SuggestUniqueName($"{source.Name}-copy", _existingNames);
        UpdateValidation();
    }

    public string NewDistroName { get; private set; } = string.Empty;

    private void OnDialogLoaded(object sender, RoutedEventArgs e)
    {
        NewNameTextBox.Focus();
        NewNameTextBox.SelectAll();
    }

    private void OnNameTextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateValidation();
    }

    private void OnCloneClick(object sender, RoutedEventArgs e)
    {
        UpdateValidation();
        if (!CloneButton.IsEnabled)
        {
            return;
        }

        NewDistroName = NewNameTextBox.Text;
        DialogResult = true;
    }

    private void UpdateValidation()
    {
        if (CloneButton is null || NewNameTextBox is null)
        {
            return;
        }

        string? error = DistroNameValidator.Validate(NewNameTextBox.Text, _existingNames);
        if (error is not null)
        {
            NameErrorTextBlock.Text = error;
            NameErrorTextBlock.Visibility = Visibility.Visible;
            CloneButton.IsEnabled = false;
        }
        else
        {
            NameErrorTextBlock.Text = string.Empty;
            NameErrorTextBlock.Visibility = Visibility.Collapsed;
            CloneButton.IsEnabled = true;
        }
    }
}
