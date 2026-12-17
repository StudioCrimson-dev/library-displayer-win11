using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LibraryDisplayer.Services;

namespace LibraryDisplayer.ViewModels;

/// <summary>The screen shown to an audience. It only ever knows about the chosen collections and wishlist.</summary>
public partial class ShowcaseViewModel(
    AppSettings settings, SteamWebApi api, AppearanceViewModel appearance, Action chooseCollections) : ViewModelBase
{
    public AppearanceViewModel Appearance => appearance;

    private readonly CancellationTokenSource _closed = new();

    [ObservableProperty]
    public partial IReadOnlyList<ShelfViewModel> Shelves { get; private set; } = [];

    [ObservableProperty]
    public partial string Search { get; set; } = "";

    [ObservableProperty]
    public partial bool MostPlayedFirst { get; set; }

    [ObservableProperty]
    public partial bool HasPlaytimes { get; private set; }

    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    /// <summary>Shown in place of the shelves.</summary>
    [ObservableProperty]
    public partial string? Message { get; private set; }

    /// <summary>Shown above the shelves.</summary>
    [ObservableProperty]
    public partial string? Notice { get; private set; }

    [ObservableProperty]
    public partial GameViewModel? SelectedGame { get; private set; }

    partial void OnSearchChanged(string value) => Arrange();
    partial void OnMostPlayedFirstChanged(bool value) => Arrange();

    [RelayCommand]
    private async Task RefreshAsync()
    {
        var ct = _closed.Token;
        IsLoading = true;
        Message = Notice = null;
        try
        {
            await LoadAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The user went back to choose collections.
        }
        catch (SteamLocalException e)
        {
            ShowProblem(e.Message.Replace("Try again", "Refresh"));
        }
        catch (HttpRequestException)
        {
            ShowProblem("Steam couldn't be reached. Check your internet connection, then select Refresh.");
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task LoadAsync(CancellationToken ct)
    {
        var library = await Task.Run(SteamLocalLibrary.Load, ct);
        var chosen = library.Collections.Where(c => settings.SelectedCollectionIds.Contains(c.Id)).ToList();
        var sources = chosen.Select(c => (c.Name, c.AppIds)).ToList();
        var wishlistFromCache = false;
        if (settings.ShowWishlist)
        {
            try
            {
                (var wishlist, wishlistFromCache) = await api.GetWishlistAsync(library.SteamId, ct);
                if (wishlist.Count > 0)
                    sources.Add(("My wishlist", wishlist));
                else
                    AddNotice("Your wishlist is empty or private. If it's private, set Game details to Public in your Steam privacy settings, then select Refresh.");
            }
            catch (HttpRequestException)
            {
                AddNotice("Your wishlist couldn't be loaded. Select Refresh to try again.");
            }
        }

        var appIds = sources.SelectMany(s => s.AppIds).Except(settings.HiddenAppIds).ToList();
        if (appIds.Count == 0)
        {
            ShowProblem("There are no games to show from what you chose. Select Choose collections to change it.");
            return;
        }

        var (details, fromCache) = await api.GetGamesAsync(appIds, ct);
        if (fromCache || wishlistFromCache)
            AddNotice("Steam couldn't be reached, so this is the last saved copy.");
        if (settings.HideAdultGames)
            details = details.Where(d => !d.Value.IsAdult).ToDictionary();

        Dictionary<uint, int>? playtimes = null;
        if (settings.ApiKey.Length > 0 && !fromCache && details.Count > 0)
        {
            try
            {
                playtimes = await api.GetPlaytimesAsync(library.SteamId, settings.ApiKey, details.Keys, ct);
            }
            catch (SteamKeyException)
            {
                AddNotice("Playtimes are missing because Steam rejected your Web API key. Check it under Choose collections.");
            }
            catch (Exception e) when (SteamWebApi.IsConnectionProblem(e, ct))
            {
                AddNotice("Playtimes couldn't be loaded. Select Refresh to try again.");
            }
        }

        var games = details.ToDictionary(
            d => d.Key,
            d => new GameViewModel(
                d.Value, playtimes is not null && playtimes.TryGetValue(d.Key, out var m) ? m : null, api));

        SelectedGame = null;
        HasPlaytimes = playtimes is { Count: > 0 };
        MostPlayedFirst &= HasPlaytimes;
        Shelves = sources
            .Select(s => new ShelfViewModel(s.Name, s.AppIds.Where(games.ContainsKey).Select(id => games[id]).ToList()))
            .Where(s => s.HasGames)
            .ToList();
        Arrange();

        IsLoading = false;
        var owned = chosen.SelectMany(c => c.AppIds).ToHashSet();
        await Task.WhenAll(
            Task.WhenAll(games.Values.Select(g => g.LoadCoverAsync(ct))),
            api.LoadAchievementsAsync(
                library.SteamId, settings.ApiKey, games.Keys, owned, (id, a) => games[id].Achievements = a, ct));
    }

    private void Arrange()
    {
        foreach (var shelf in Shelves)
            shelf.Arrange((Search ?? "").Trim(), MostPlayedFirst);

        Message = Shelves.Any(s => s.HasGames) ? null
            : Search?.Trim().Length > 0 ? "No games match your search."
            : "There are no games to show from what you chose.";
    }

    private void AddNotice(string notice) => Notice = Notice is null ? notice : $"{Notice} {notice}";

    private void ShowProblem(string message)
    {
        Shelves = [];
        SelectedGame = null;
        Message = message;
    }

    [RelayCommand]
    private async Task OpenGameAsync(GameViewModel game)
    {
        SelectedGame = game;
        try
        {
            await game.LoadHeaderAsync(_closed.Token);
        }
        catch (OperationCanceledException)
        {
            // The user left this screen.
        }
    }

    [RelayCommand]
    private void CloseGame() => SelectedGame = null;

    [RelayCommand]
    private void HideGame()
    {
        if (SelectedGame is not { } game)
            return;

        SelectedGame = null;
        settings.HiddenAppIds.Add(game.AppId);
        foreach (var shelf in Shelves)
            shelf.Remove(game);
        Arrange();

        try
        {
            settings.Save();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Notice = "The game is hidden for now, but that couldn't be saved. It will be back next time you open the app.";
        }
    }

    [RelayCommand]
    private void ChooseCollections()
    {
        _closed.Cancel();
        chooseCollections();
    }
}
