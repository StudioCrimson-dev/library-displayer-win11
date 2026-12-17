using System;
using System.IO;
using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LibraryDisplayer.Services;

namespace LibraryDisplayer.ViewModels;

/// <summary>Switches between light and dark colors, and remembers the choice.</summary>
public partial class AppearanceViewModel : ObservableObject
{
    private readonly AppSettings _settings;

    public AppearanceViewModel(AppSettings settings)
    {
        _settings = settings;
        Apply();
    }

    /// <summary>Names the mode the button switches to.</summary>
    public string SwitchText => _settings.DarkMode ? "Light mode" : "Dark mode";

    [RelayCommand]
    private void Switch()
    {
        _settings.DarkMode = !_settings.DarkMode;
        Apply();
        OnPropertyChanged(nameof(SwitchText));
        try
        {
            _settings.Save();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The switch still works; it just won't be remembered.
        }
    }

    private void Apply()
    {
        if (Application.Current is { } app)
            app.RequestedThemeVariant = _settings.DarkMode ? ThemeVariant.Dark : ThemeVariant.Light;
    }
}
