using System.Windows;
using System.Windows.Threading;
using WslManager.App.Demo;

namespace WslManager.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;

        bool isDemo = e.Args.Any(arg => string.Equals(arg, "--demo", StringComparison.OrdinalIgnoreCase));
        if (!isDemo)
        {
            MessageBox.Show(
                "실제 서비스는 Task 6에서 연결됩니다.",
                "WSL Manager",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        var wslService = new DemoWslService();
        var resourceService = new DemoResourceService(wslService);
        var viewModel = new MainViewModel(wslService, resourceService);

        var mainWindow = new MainWindow(viewModel, isDemo: true);
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        string message = MainViewModel.FormatExceptionMessage(e.Exception);
        MessageBox.Show(
            message,
            "예기치 않은 오류",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }
}
