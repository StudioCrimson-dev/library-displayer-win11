using System;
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
    public string Description => game.Description;
    public string Developer => game.Developer;
    public int MinutesPlayed => minutesPlayed ?? 0;
    public string? PlaytimeText => minutesPlayed is { } minutes ? Format.Playtime(minutes) : null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AchievementText), nameof(HasProgress), nameof(Unlocked), nameof(AchievementTotal))]
    public partial Achievements? Achievements { get; set; }

    public string? AchievementText => Achievements is { } a ? Format.Achievements(a) : null;
    public bool HasProgress => Achievements?.Unlocked is not null;
    public int Unlocked => Achievements?.Unlocked ?? 0;
    public int AchievementTotal => Achievements?.Total ?? 1;

    [ObservableProperty]
    public partial Bitmap? Cover { get; private set; }

    [ObservableProperty]
    public partial Bitmap? Header { get; private set; }

    public async Task LoadCoverAsync(CancellationToken ct) =>
        Cover ??= await LoadAsync(game.CoverUrl, 450, ct) ?? await LoadAsync(game.HeaderUrl, 450, ct);

    public async Task LoadHeaderAsync(CancellationToken ct) =>
        Header ??= await LoadAsync(game.HeaderUrl, 920, ct);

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
