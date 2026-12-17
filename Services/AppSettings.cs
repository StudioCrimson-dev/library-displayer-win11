using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace LibraryDisplayer.Services;

/// <summary>User choices. Stored in the user's config folder, never in the repository.</summary>
public sealed class AppSettings
{
    private static readonly string FilePath = Path.Combine(AppPaths.Config, "settings.json");

    public List<string> SelectedCollectionIds { get; set; } = [];
    public bool ShowWishlist { get; set; }
    public List<uint> HiddenAppIds { get; set; } = [];
    public bool HideAdultGames { get; set; } = true;
    public bool DarkMode { get; set; }
    public string ApiKey { get; set; } = "";

    public static AppSettings Load()
    {
        try
        {
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new AppSettings();
        }
    }

    public void Save()
    {
        Directory.CreateDirectory(AppPaths.Config);
        // Holds the API key. %APPDATA% is readable only by the signed-in user and administrators.
        using var stream = new FileStream(FilePath, FileMode.Create, FileAccess.Write);
        JsonSerializer.Serialize(stream, this);
    }
}
