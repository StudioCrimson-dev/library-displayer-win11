using System;
using System.Collections.Generic;
using System.Globalization;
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
public partial class ShowcaseViewModel : ViewModelBase
{
    private readonly AppSettings _settings;
    private readonly SteamWebApi _api;
    private readonly Action _chooseCollections;
    private readonly CancellationTokenSource _closed = new();
    private List<(string Name, List<GameViewModel> Games)> _collections = [];

    public ShowcaseViewModel(
        AppSettings settings, SteamWebApi api, AppearanceViewModel appearance, Action chooseCollections)
    {
        _settings = settings;
        _api = api;
        _chooseCollections = chooseCollections;
        Appearance = appearance;
        Filter.Changed += Arrange;
    }

    public AppearanceViewModel Appearance { get; }
    public GameFilter Filter { get; } = new();

    [ObservableProperty]
    public partial IReadOnlyList<ShelfViewModel> Shelves { get; private set; } = [];

    /// <summary>The top game for the current sort, shown large above the shelves.</summary>
    [ObservableProperty]
    public partial GameViewModel? Spotlight { get; private set; }

    [ObservableProperty]
    public partial string? SpotlightReason { get; private set; }

    [ObservableProperty]
    public partial string? Summary { get; private set; }

    [ObservableProperty]
    public partial string? ResultText { get; private set; }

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
        var chosen = library.Collections.Where(c => _settings.SelectedCollectionIds.Contains(c.Id)).ToList();
        var sources = chosen.Select(c => (c.Name, c.AppIds)).ToList();
        var wishlistFromCache = false;
        if (_settings.ShowWishlist)
        {
            try
            {
                (var wishlist, wishlistFromCache) = await _api.GetWishlistAsync(library.SteamId, ct);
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

        var appIds = sources.SelectMany(s => s.AppIds).Except(_settings.HiddenAppIds).ToList();
        if (appIds.Count == 0)
        {
            ShowProblem("There are no games to show from what you chose. Select Choose collections to change it.");
            return;
        }

        var (details, fromCache) = await _api.GetGamesAsync(appIds, ct);
        if (fromCache || wishlistFromCache)
            AddNotice("Steam couldn't be reached, so this is the last saved copy.");
        if (_settings.HideAdultGames)
            details = details.Where(d => !d.Value.IsAdult).ToDictionary();

        Dictionary<uint, int>? playtimes = null;
        if (_settings.ApiKey.Length > 0 && !fromCache && details.Count > 0)
        {
            try
            {
                playtimes = await _api.GetPlaytimesAsync(library.SteamId, _settings.ApiKey, details.Keys, ct);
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
                d.Value, playtimes is not null && playtimes.TryGetValue(d.Key, out var m) ? m : null, _api));

        SelectedGame = null;
        foreach (var (id, achievements) in _api.GetSavedAchievements(library.SteamId))
            if (games.TryGetValue(id, out var game))
                game.Achievements = achievements;
        _collections = sources
            .Select(s => (s.Name, s.AppIds.Where(games.ContainsKey).Select(id => games[id]).ToList()))
            .ToList();
        Filter.SetGames(games.Values, playtimes is { Count: > 0 });

        IsLoading = false;
        var owned = chosen.SelectMany(c => c.AppIds).ToHashSet();
        await Task.WhenAll(
            Task.WhenAll(games.Values.Select(g => g.LoadCoverAsync(ct))),
            LoadAchievementsAsync());

        async Task LoadAchievementsAsync()
        {
            await _api.LoadAchievementsAsync(
                library.SteamId, _settings.ApiKey, games.Keys, owned, (id, a) => games[id].Achievements = a, ct);
            Arrange(); // Once at the end, so games don't jump around while counts arrive.
        }
    }

    private void Arrange()
    {
        var all = _collections.SelectMany(c => c.Games).Distinct().ToList();
        var matches = Filter.Apply(all);
        foreach (var game in all)
            game.SortNote = Filter.Sort?.Note?.Invoke(game);

        var shelves = Filter.GroupByCollection
            ? _collections.Select(c => new ShelfViewModel(c.Name, Filter.Apply(c.Games)))
            : [new ShelfViewModel("All games", matches)];
        Shelves = shelves.Where(s => s.VisibleGames.Count > 0).ToList();

        Summary = Summarize(all);
        ResultText = Filter.IsFiltering ? $"{matches.Count} of {Format.GameCount(all.Count)}" : null;
        Message = matches.Count > 0 ? null
            : Filter.IsFiltering ? "No games match. Try clearing the filters."
            : "There are no games to show from what you chose.";
        ChooseSpotlight(matches);
    }

    private void ChooseSpotlight(IReadOnlyList<GameViewModel> matches)
    {
        // Sorting by name has no meaningful winner, so feature the most achievements instead.
        SortOption?[] reasons = [Filter.Sort, GameFilter.ByAchievements, GameFilter.ByReviews];
        foreach (var reason in reasons)
        {
            if (reason?.Rank is not { } rank
                || matches.MaxBy(g => rank(g) ?? double.MinValue) is not { } best
                || rank(best) is null or 0
                || best.IsSuggestive)
                continue;
            Spotlight = best;
            SpotlightReason = reason.Text;
            _ = LoadHeroAsync(Spotlight);
            return;
        }

        Spotlight = null;
    }

    private static string? Summarize(IReadOnlyCollection<GameViewModel> games)
    {
        if (games.Count == 0)
            return null;

        var unlocked = games.Sum(g => g.Unlocked);
        var completed = games.Count(g => g.IsCompleted);
        var text = Format.GameCount(games.Count);
        if (unlocked > 0)
            text += string.Create(CultureInfo.InvariantCulture, $", {unlocked:N0} achievements unlocked");
        if (completed > 0)
            text += $", {completed} completed";
        return text;
    }

    private void AddNotice(string notice) => Notice = Notice is null ? notice : $"{Notice} {notice}";

    private void ShowProblem(string message)
    {
        _collections = [];
        Shelves = [];
        Spotlight = SelectedGame = null;
        Summary = ResultText = null;
        Message = message;
    }

    [RelayCommand]
    private Task OpenGameAsync(GameViewModel game)
    {
        SelectedGame = game;
        return LoadHeroAsync(game);
    }

    private async Task LoadHeroAsync(GameViewModel game)
    {
        try
        {
            await game.LoadHeroAsync(_closed.Token);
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
        _settings.HiddenAppIds.Add(game.AppId);
        foreach (var (_, games) in _collections)
            games.Remove(game);
        Arrange();

        try
        {
            _settings.Save();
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
        _chooseCollections();
    }
}
