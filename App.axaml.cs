using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using LibraryDisplayer.Services;
using LibraryDisplayer.ViewModels;
using LibraryDisplayer.Views;

namespace LibraryDisplayer;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = new MainViewModel(AppSettings.Load(), new SteamWebApi()),
            };
        }

        base.OnFrameworkInitializationCompleted();
    }
}