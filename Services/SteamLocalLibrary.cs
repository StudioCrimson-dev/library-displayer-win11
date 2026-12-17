using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using LibraryDisplayer.Models;
using Microsoft.Win32;

namespace LibraryDisplayer.Services;

public sealed record LocalLibrary(ulong SteamId, IReadOnlyList<SteamCollection> Collections);

public sealed class SteamLocalException(string message) : Exception(message);

/// <summary>
/// Reads collections from the installed Steam app. The Steam Web API has no endpoint for them.
/// Read-only: nothing in Steam's folder is ever changed.
/// </summary>
public static partial class SteamLocalLibrary
{
    private const ulong SteamIdBase = 76561197960265728;
    private const string CollectionPrefix = "user-collections.";
    private const string HiddenCollection = "user-collections.hidden";

    public static LocalLibrary Load()
    {
        var root = FindSteamFolder()
            ?? throw new SteamLocalException("Steam wasn't found on this computer. Install it, sign in, then select Try again.");
        var steamId = FindCurrentUser(root)
            ?? throw new SteamLocalException("No Steam account was found. Sign in to the Steam app, then select Try again.");

        var file = Path.Combine(root, "userdata", (steamId - SteamIdBase).ToString(), "config",
            "cloudstorage", "cloud-storage-namespace-1.json");
        if (!File.Exists(file))
            throw new SteamLocalException("Steam hasn't saved any collections yet. Open your library in Steam once, then select Try again.");

        try
        {
            return new LocalLibrary(steamId, ParseCollections(ReadShared(file)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            throw new SteamLocalException("Steam's collections couldn't be read. Steam may be saving them now. Wait a moment, then select Try again.");
        }
    }

    /// <summary>Games the user has hidden in Steam are left out of every collection.</summary>
    public static IReadOnlyList<SteamCollection> ParseCollections(string json)
    {
        var collections = new List<SteamCollection>();
        HashSet<uint> hidden = [];

        using var document = JsonDocument.Parse(json);
        foreach (var pair in document.RootElement.EnumerateArray())
        {
            var key = pair[0].GetString() ?? "";
            if (!key.StartsWith(CollectionPrefix, StringComparison.Ordinal)
                || (pair[1].TryGetProperty("is_deleted", out var deleted) && deleted.ValueKind == JsonValueKind.True)
                || !pair[1].TryGetProperty("value", out var value)
                || value.GetString() is not { Length: > 0 } raw)
                continue;

            using var body = JsonDocument.Parse(raw);
            var data = body.RootElement;
            if (data.ValueKind != JsonValueKind.Object)
                continue;

            var ids = ReadIds(data, "added").Except(ReadIds(data, "removed")).ToList();
            if (key == HiddenCollection)
            {
                hidden = [.. ids];
                continue;
            }

            var name = data.TryGetProperty("name", out var n) ? n.GetString() : null;
            var isDynamic = data.TryGetProperty("filterSpec", out var f) && f.ValueKind == JsonValueKind.Object;
            collections.Add(new SteamCollection(key, name ?? "Untitled collection", ids, isDynamic));
        }

        return collections
            .Select(c => c with { AppIds = c.AppIds.Where(id => !hidden.Contains(id)).ToList() })
            .Where(c => c.AppIds.Count > 0)
            .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static IEnumerable<uint> ReadIds(JsonElement data, string property) =>
        data.TryGetProperty(property, out var array) && array.ValueKind == JsonValueKind.Array
            ? array.EnumerateArray()
                .Where(e => e.ValueKind == JsonValueKind.Number && e.TryGetUInt32(out _))
                .Select(e => e.GetUInt32())
            : [];

    /// <summary>
    /// Steam records where it is installed in the registry. Older installs may only have the
    /// machine-wide entry, so the default install folders are checked last.
    /// </summary>
    private static string? FindSteamFolder()
    {
        List<string?> candidates =
        [
            Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string,
            Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath", null) as string,
            Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam", "InstallPath", null) as string,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Steam"),
        ];

        return candidates
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Select(c => Path.GetFullPath(c!)) // SteamPath is stored with forward slashes
            .FirstOrDefault(c => Directory.Exists(Path.Combine(c, "userdata")));
    }

    /// <summary>The account that signed in to Steam most recently on this computer.</summary>
    private static ulong? FindCurrentUser(string root)
    {
        var file = Path.Combine(root, "config", "loginusers.vdf");
        if (!File.Exists(file))
            return null;

        return UserBlock().Matches(ReadShared(file))
            .Select(m => (
                Id: ulong.Parse(m.Groups[1].Value),
                LastUsed: Timestamp().Match(m.Groups[2].Value) is { Success: true } t ? long.Parse(t.Groups[1].Value) : 0))
            .OrderByDescending(u => u.LastUsed)
            .Select(u => (ulong?)u.Id)
            .FirstOrDefault();
    }

    private static string ReadShared(string file)
    {
        // Steam is usually running, so allow it to keep writing while we read.
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    [GeneratedRegex("\"(\\d{17})\"\\s*\\{([^}]*)\\}")]
    private static partial Regex UserBlock();

    [GeneratedRegex("\"timestamp\"\\s*\"(\\d+)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Timestamp();
}
