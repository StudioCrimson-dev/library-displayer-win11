using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using LibraryDisplayer.Models;

namespace LibraryDisplayer.ViewModels;

/// <param name="Rank">Higher comes first. Games without a rank go last.</param>
/// <param name="Note">What to show under each game, for facts that aren't always visible.</param>
public sealed record SortOption(string Text, Func<GameViewModel, double?>? Rank, Func<GameViewModel, string?>? Note = null)
{
    public override string ToString() => Text;
}

public sealed record FilterOption(string Text, Func<GameViewModel, bool>? Matches = null)
{
    public override string ToString() => Text;
}

/// <summary>The search, sort and filter choices above the shelves.</summary>
public partial class GameFilter : ObservableObject
{
    private static readonly SortOption ByName = new("Name", null);
    private static readonly SortOption ByPlaytime = new("Most played", g => g.MinutesPlayed);

    public static readonly SortOption ByAchievements = new("Most achievements", g => g.Achievements?.Unlocked);
    public static readonly SortOption ByReviews = new("Best reviewed", g => g.ReviewRank, g => g.ReviewText);

    private static readonly FilterOption AnyGenre = new("Any genre");

    private bool _isUpdating;

    public GameFilter()
    {
        SortOptions = BuildSortOptions(false);
        Reset();
    }

    public event Action? Changed;

    public IReadOnlyList<FilterOption> ProgressOptions { get; } =
    [
        new("Any progress"),
        new("Completed", g => g.Completion is 1),
        new("In progress", g => g.Completion is > 0 and < 1),
        new("No achievements yet", g => g.Completion is 0),
    ];

    public IReadOnlyList<FilterOption> PlayerOptions { get; } =
    [
        new("Any players"),
        new("Single-player", g => g.Players.HasFlag(PlayerModes.SinglePlayer)),
        new("Multiplayer", g => g.Players.HasFlag(PlayerModes.Multiplayer)),
        new("Co-op", g => g.Players.HasFlag(PlayerModes.CoOp)),
        new("Same screen", g => g.Players.HasFlag(PlayerModes.SameScreen)),
    ];

    [ObservableProperty]
    public partial IReadOnlyList<SortOption> SortOptions { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<FilterOption> GenreOptions { get; private set; } = [AnyGenre];

    // The boxes briefly report null while their options are replaced.
    [ObservableProperty]
    public partial SortOption? Sort { get; set; }

    [ObservableProperty]
    public partial FilterOption? Genre { get; set; }

    [ObservableProperty]
    public partial FilterOption? Progress { get; set; }

    [ObservableProperty]
    public partial FilterOption? Players { get; set; }

    [ObservableProperty]
    public partial string? Search { get; set; }

    [ObservableProperty]
    public partial bool GroupByCollection { get; set; } = true;

    public bool IsFiltering =>
        SearchText.Length > 0 || new[] { Genre, Progress, Players }.Any(f => f?.Matches is not null);

    private string SearchText => (Search ?? "").Trim();

    partial void OnSortChanged(SortOption? value) => Notify();
    partial void OnGenreChanged(FilterOption? value) => Notify();
    partial void OnProgressChanged(FilterOption? value) => Notify();
    partial void OnPlayersChanged(FilterOption? value) => Notify();
    partial void OnSearchChanged(string? value) => Notify();
    partial void OnGroupByCollectionChanged(bool value) => Notify();

    /// <summary>Offers only the choices that suit the loaded games, keeping the current ones where possible.</summary>
    public void SetGames(IReadOnlyCollection<GameViewModel> games, bool hasPlaytimes) => Update(() =>
    {
        var sort = Sort?.Text;
        var genre = Genre?.Text;

        SortOptions = BuildSortOptions(hasPlaytimes);
        Sort = SortOptions.FirstOrDefault(o => o.Text == sort) ?? ByName;

        GenreOptions = games.SelectMany(g => g.Genres).Distinct().Order(StringComparer.InvariantCultureIgnoreCase)
            .Select(name => new FilterOption(name, g => g.Genres.Contains(name)))
            .Prepend(AnyGenre).ToList();
        Genre = GenreOptions.FirstOrDefault(o => o.Text == genre) ?? AnyGenre;
    });

    public List<GameViewModel> Apply(IEnumerable<GameViewModel> games)
    {
        var filters = new[] { Genre, Progress, Players }.Select(f => f?.Matches).OfType<Func<GameViewModel, bool>>().ToList();
        var byName = games
            .Where(g => g.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase) && filters.All(f => f(g)))
            .OrderBy(g => g.Name, StringComparer.InvariantCultureIgnoreCase);
        return (Sort?.Rank is { } rank ? byName.OrderByDescending(g => rank(g) ?? double.MinValue) : byName).ToList();
    }

    [RelayCommand]
    private void ClearFilters() => Update(Reset);

    private void Reset()
    {
        Sort ??= ByName;
        Genre = AnyGenre;
        Progress = ProgressOptions[0];
        Players = PlayerOptions[0];
        Search = "";
    }

    private static IReadOnlyList<SortOption> BuildSortOptions(bool hasPlaytimes) =>
    [
        ByName,
        ByAchievements,
        new("Highest completion", g => g.Completion, g => g.CompletionText),
        .. hasPlaytimes ? [ByPlaytime] : Array.Empty<SortOption>(),
        ByReviews,
        new("Newest", g => g.Released?.ToUnixTimeSeconds(), g => g.ReleasedText),
        new("Oldest", g => -g.Released?.ToUnixTimeSeconds(), g => g.ReleasedText),
    ];

    private void Update(Action change)
    {
        _isUpdating = true;
        change();
        _isUpdating = false;
        Notify();
    }

    private void Notify()
    {
        if (_isUpdating)
            return;
        OnPropertyChanged(nameof(IsFiltering));
        Changed?.Invoke();
    }
}
