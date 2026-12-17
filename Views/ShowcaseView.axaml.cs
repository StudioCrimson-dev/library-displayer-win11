using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using LibraryDisplayer.ViewModels;

namespace LibraryDisplayer.Views;

public partial class ShowcaseView : UserControl
{
    private IDisposable? _windowState;

    public ShowcaseView() => InitializeComponent();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (TopLevel.GetTopLevel(this) is Window window)
            _windowState = window.GetObservable(Window.WindowStateProperty).Subscribe(new StateObserver(this));
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _windowState?.Dispose();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        Classes.Set("narrow", e.NewSize.Width < 920);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && DataContext is ShowcaseViewModel { SelectedGame: not null } showcase)
        {
            showcase.CloseGameCommand.Execute(null);
            e.Handled = true;
        }

        base.OnKeyDown(e);
    }

    private void OnGameClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: GameViewModel game } && DataContext is ShowcaseViewModel showcase)
        {
            showcase.OpenGameCommand.Execute(game);
            Dispatcher.UIThread.Post(() => CloseButton.Focus());
        }
    }

    private void OnScrimPressed(object? sender, PointerPressedEventArgs e) =>
        (DataContext as ShowcaseViewModel)?.CloseGameCommand.Execute(null);

    private void OnFullScreenClick(object? sender, RoutedEventArgs e) =>
        (TopLevel.GetTopLevel(this) as MainWindow)?.ToggleFullScreen();

    private void ShowWindowState(WindowState state)
    {
        var isFullScreen = state == WindowState.FullScreen;
        Classes.Set("large", isFullScreen);
        FullScreenButton.Content = isFullScreen ? "Exit full screen" : "Full screen";
    }

    private sealed class StateObserver(ShowcaseView view) : IObserver<WindowState>
    {
        public void OnNext(WindowState value) => view.ShowWindowState(value);
        public void OnCompleted() { }
        public void OnError(Exception error) { }
    }
}
