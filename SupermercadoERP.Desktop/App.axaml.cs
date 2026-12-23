using System;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using SupermercadoERP.Desktop.Services;
using SupermercadoERP.Desktop.ViewModels;
using SupermercadoERP.Desktop.Views;

namespace SupermercadoERP.Desktop;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        LocalServerManager.Instance.EnsureStarted();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownRequested += (_, _) => LocalServerManager.Instance.Stop();
            AppDomain.CurrentDomain.ProcessExit += (_, _) => LocalServerManager.Instance.Stop();

            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainWindowViewModel()
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
