using System.Windows;
using System.Windows.Threading;
using WslManager.App.Demo;
using WslManager.Core;

namespace WslManager.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += OnDispatcherUnhandledException;

        bool isDemo = e.Args.Any(arg => string.Equals(arg, "--demo", StringComparison.OrdinalIgnoreCase));
        IWslService wslService;
        IResourceService resourceService;
        if (isDemo)
        {
            var demo = new DemoWslService();
            wslService = demo;
            resourceService = new DemoResourceService(demo);
        }
        else
        {
            var runner = new ProcessRunner();
            wslService = new WslService(runner, new DistroRegistry(), HostEnvironment.FreeBytes, HostEnvironment.InstallRoot);
            resourceService = new ResourceService(runner, HostEnvironment.ReadHost, HostEnvironment.WslConfigPath);
        }

        var mainWindow = new MainWindow(new MainViewModel(wslService, resourceService), isDemo);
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
