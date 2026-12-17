using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using LibraryDisplayer.Services;

namespace LibraryDisplayer.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private readonly AppSettings _settings;
    private readonly SteamWebApi _api;
    private readonly AppearanceViewModel _appearance;

    [ObservableProperty]
    public partial ViewModelBase? CurrentPage { get; private set; }

    public MainViewModel(AppSettings settings, SteamWebApi api)
    {
        _settings = settings;
        _api = api;
        _appearance = new AppearanceViewModel(settings);

        // Once set up, open straight to the shelves so private collection names never flash on screen.
        if (_settings.SelectedCollectionIds.Any() || _settings.ShowWishlist)
            OpenShowcase();
        else
            OpenSetup();
    }

    private void OpenSetup() => CurrentPage = new SetupViewModel(_settings, _appearance, OpenShowcase);

    private void OpenShowcase()
    {
        var showcase = new ShowcaseViewModel(_settings, _api, _appearance, OpenSetup);
        CurrentPage = showcase;
        showcase.RefreshCommand.Execute(null);
    }
}
