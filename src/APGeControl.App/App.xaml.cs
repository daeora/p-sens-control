using System.Windows;
using APGeControl.App.Tray;
using APGeControl.App.ViewModels;
using APGeControl.Core.Power;
using APGeControl.Core.Services;

namespace APGeControl.App;

public partial class App : Application
{
    private PredatorService? _service;
    private PowerPlanService? _powerService;
    private MainViewModel? _viewModel;
    private TrayIcon? _tray;
    private MainWindow? _window;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _service = new PredatorService();
        _powerService = new PowerPlanService();
        _viewModel = new MainViewModel(_service, _powerService);

        _window = new MainWindow { DataContext = _viewModel };
        _tray = new TrayIcon(_viewModel, _window);

        var startMinimized = e.Args.Any(a =>
            a.Equals("--tray", StringComparison.OrdinalIgnoreCase));

        if (!startMinimized)
        {
            _window.Show();
        }

        _ = _viewModel.InitializeAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _viewModel?.Dispose();
        _service?.Dispose();
        base.OnExit(e);
    }
}
