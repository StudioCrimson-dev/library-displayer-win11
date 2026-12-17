using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using LibraryDisplayer.Models;
using LibraryDisplayer.Services;

namespace LibraryDisplayer.ViewModels;

public partial class GameViewModel(Game game, int? minutesPlayed, SteamWebApi api) : ViewModelBase
{
    public uint AppId => game.AppId;
    public string Name => game.Name;
    public bool IsSuggestive => game.IsSuggestive;
    public string Description => game.Description;
    public string Developer => game.Developer;
    public string? MadeByText => game.Developer.Length > 0 ? $"Made by {game.Developer}" : null;
    public IReadOnlyList<string> Genres => game.Genres ?? [];
    public string GenresText => string.Join(", ", Genres);
    public PlayerModes Players => game.Players;
    public string PlayersText => Format.Players(game.Players);
    public DateTimeOffset? Released => game.Released;
    public string? ReleasedText => game.Released?.ToString("MMMM yyyy", CultureInfo.InvariantCulture);
    public double? ReviewRank => game.ReviewScore is { } score ? score * 1000 + (game.PositivePercent ?? 0) : null;
    public string? ReviewText => ReviewRank is not null && game.PositivePercent is { } percent ? $"{percent}% positive reviews" : null;

    public int? MinutesPlayed => minutesPlayed;
    public string? PlaytimeText => minutesPlayed is { } minutes ? Format.Playtime(minutes) : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AchievementText), nameof(HasProgress), nameof(Unlocked), nameof(AchievementTotal),
        nameof(CompletionText), nameof(IsCompleted))]
    public partial Achievements? Achievements { get; set; }

    public string? AchievementText => Achievements is { } a ? Format.Achievements(a) : null;
    public bool HasProgress => Achievements?.Unlocked is not null;
    public double? Completion => Achievements is { Unlocked: { } unlocked, Total: > 0 and var total }
        ? Math.Min(1, (double)unlocked / total)
        : null;
    public string? CompletionText => Completion is { } c ? $"{Math.Floor(c * 100)}% complete" : null;
    public bool IsCompleted => Completion is 1;
    public int Unlocked => Achievements?.Unlocked ?? 0;
    public int AchievementTotal => Achievements?.Total ?? 1;

    [ObservableProperty]
    public partial Bitmap? Cover { get; private set; }

    /// <summary>The fact the games are sorted by, when it isn't already on show.</summary>
    [ObservableProperty]
    public partial string? SortNote { get; set; }

    /// <summary>Wide artwork for the spotlight and the details page.</summary>
    [ObservableProperty]
    public partial Bitmap? Hero { get; private set; }

    public async Task LoadCoverAsync(CancellationToken ct) =>
        Cover ??= await LoadAsync(game.CoverUrl, 450, ct) ?? await LoadAsync(game.HeaderUrl, 450, ct);

    public async Task LoadHeroAsync(CancellationToken ct) =>
        Hero ??= await LoadAsync(game.HeroUrl, 1920, ct) ?? await LoadAsync(game.HeaderUrl, 920, ct);

    private async Task<Bitmap?> LoadAsync(string? url, int width, CancellationToken ct)
    {
        if (url is null || await api.GetArtAsync(url, ct) is not { } bytes)
            return null;
        try
        {
            return await Task.Run(() => Bitmap.DecodeToWidth(new MemoryStream(bytes), width), ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return null; // A damaged image falls back to the game's name.
        }
    }
}
