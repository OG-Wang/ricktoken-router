using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using RickTokenRouter.Core;

namespace RickTokenRouter.Desktop;

public sealed partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var viewModel = new MainWindowViewModel();
            SetTrayLanguage(viewModel.Language);
            var window = new MainWindow { DataContext = viewModel };
            window.Closed += (_, _) => viewModel.Dispose();
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }

    public void SetTrayLanguage(AppLanguage language)
    {
        if (TrayIcon.GetIcons(this) is not { Count: > 0 } icons || icons[0].Menu is not { } menu)
        {
            return;
        }

        if (menu.Items.OfType<NativeMenuItem>().FirstOrDefault() is { } openItem)
        {
            openItem.Header = Localization.Get("open_main_window", language);
        }

        if (menu.Items.OfType<NativeMenuItem>().Skip(1).FirstOrDefault() is { } exitItem)
        {
            exitItem.Header = Localization.Get("exit", language);
        }
    }

    public void MinimizeToTray(MainWindow window)
    {
        window.Hide();
        SetTrayIconVisible(true);
    }

    private void OnTrayIconClicked(object? sender, EventArgs e) => ShowMainWindow();

    private void OnOpenMainWindow(object? sender, EventArgs e) => ShowMainWindow();

    private void OnExitFromTray(object? sender, EventArgs e)
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Shutdown();
        }
    }

    private void ShowMainWindow()
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop ||
            desktop.MainWindow is not { } window)
        {
            return;
        }

        SetTrayIconVisible(false);
        window.Show();
        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        window.Activate();
    }

    private void SetTrayIconVisible(bool visible)
    {
        if (TrayIcon.GetIcons(this) is { Count: > 0 } icons)
        {
            icons[0].IsVisible = visible;
        }
    }
}
