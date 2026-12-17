using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LibraryDisplayer.Models;
using LibraryDisplayer.Services;

namespace LibraryDisplayer.ViewModels;

public partial class CollectionChoice(SteamCollection collection, bool isSelected, Action changed) : ObservableObject
{
    public string Id => collection.Id;
    public string Name => collection.Name;
    public string CountText => Format.GameCount(collection.AppIds.Count)
        + (collection.IsDynamic ? " (dynamic: only games you added by hand)" : "");

    [ObservableProperty]
    public partial bool IsSelected { get; set; } = isSelected;

    partial void OnIsSelectedChanged(bool value) => changed();
}

public partial class SetupViewModel : ViewModelBase
{
    private readonly AppSettings _settings;
    private readonly Action _showGames;

    [ObservableProperty]
    public partial IReadOnlyList<CollectionChoice> Collections { get; private set; } = [];

    [ObservableProperty]
    public partial string? Problem { get; private set; }

    [ObservableProperty]
    public partial string SelectionText { get; private set; } = "";

    [ObservableProperty]
    public partial bool ShowWishlist { get; set; }

    partial void OnShowWishlistChanged(bool value) => SelectionChanged();

    [ObservableProperty]
    public partial string? HiddenGamesText { get; private set; }

    [ObservableProperty]
    public partial bool HideAdultGames { get; set; }

    [ObservableProperty]
    public partial string ApiKey { get; set; }

    public AppearanceViewModel Appearance { get; }

    public SetupViewModel(AppSettings settings, AppearanceViewModel appearance, Action showGames)
    {
        Appearance = appearance;
        _settings = settings;
        _showGames = showGames;
        ShowWishlist = settings.ShowWishlist;
        HideAdultGames = settings.HideAdultGames;
        ApiKey = settings.ApiKey;
        if (settings.HiddenAppIds.Count > 0)
            HiddenGamesText = $"You've hidden {Format.GameCount(settings.HiddenAppIds.Count)}.";
        LoadCollections();
    }

    /// <summary>Saved with the other choices when the user selects Show my games.</summary>
    [RelayCommand]
    private void UnhideGames()
    {
        _settings.HiddenAppIds.Clear();
        HiddenGamesText = null;
    }

    [RelayCommand]
    private void LoadCollections()
    {
        Problem = null;
        try
        {
            var collections = SteamLocalLibrary.Load().Collections;
            Collections = collections
                .Select(c => new CollectionChoice(c, _settings.SelectedCollectionIds.Contains(c.Id), SelectionChanged))
                .ToList();
            if (Collections.Count == 0)
                Problem = "You don't have any collections with games in them. In Steam, right-click a game, choose Add to, then select Try again.";
        }
        catch (SteamLocalException e)
        {
            Collections = [];
            Problem = e.Message;
        }

        SelectionChanged();
    }

    private bool CanShowGames() => ShowWishlist || Collections.Any(c => c.IsSelected);

    [RelayCommand(CanExecute = nameof(CanShowGames))]
    private void ShowGames()
    {
        _settings.SelectedCollectionIds = Collections.Where(c => c.IsSelected).Select(c => c.Id).ToList();
        _settings.ShowWishlist = ShowWishlist;
        _settings.HideAdultGames = HideAdultGames;
        _settings.ApiKey = (ApiKey ?? "").Trim();
        try
        {
            _settings.Save();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Problem = $"Your choices couldn't be saved to {AppPaths.Config}. Check that you can write to that folder.";
            return;
        }

        _showGames();
    }

    private void SelectionChanged()
    {
        var count = Collections.Count(c => c.IsSelected);
        var collections = count == 1 ? "1 collection" : $"{count} collections";
        SelectionText = (count, ShowWishlist) switch
        {
            (0, false) => "Select a collection or your wishlist",
            (0, true) => "Your wishlist selected",
            (_, false) => $"{collections} selected",
            (_, true) => $"{collections} and your wishlist selected",
        };
        ShowGamesCommand.NotifyCanExecuteChanged();
    }
}
