using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using LibraryDisplayer.Models;

namespace LibraryDisplayer.Services;

public sealed class SteamKeyException() : Exception("Steam rejected the Web API key.");

/// <summary>
/// Steam Web API client. Only ever asks about the app IDs it is given, so the rest of the
/// library is never downloaded. Game details and artwork are cached for offline use.
/// </summary>
public sealed partial class SteamWebApi(HttpMessageHandler? handler = null)
{
    private const string ApiRoot = "https://api.steampowered.com/";
    private const string CommunityRoot = "https://steamcommunity.com/";
    private const string ArtRoot = "https://shared.cloudflare.steamstatic.com/store_item_assets/";
    private const int BatchSize = 50;

    // Steam content descriptors: 1 = some nudity or sexual content, 3 = adult only sexual content, 4 = frequent nudity or sexual content.
    private static readonly int[] AdultDescriptors = [3, 4];
    private static readonly int[] SuggestiveDescriptors = [1, 3, 4];

    private static readonly string DetailsFile = Path.Combine(AppPaths.Cache, "games.json");
    private static readonly string ArtFolder = Path.Combine(AppPaths.Cache, "art");

    private readonly HttpClient _http = new(handler ?? new HttpClientHandler()) { Timeout = TimeSpan.FromSeconds(20) };
    private readonly SemaphoreSlim _artSlots = new(8);
    private readonly SemaphoreSlim _achievementSlots = new(4); // Steam limits busy clients

    /// <returns>The games, and whether saved details had to be used because Steam was unreachable.</returns>
    public async Task<(Dictionary<uint, Game> Games, bool FromCache)> GetGamesAsync(
        IReadOnlyCollection<uint> appIds, CancellationToken ct)
    {
        var saved = LoadSaved<Dictionary<uint, Game>>(DetailsFile) ?? [];
        var games = new Dictionary<uint, Game>();
        try
        {
            foreach (var batch in appIds.Chunk(BatchSize))
            {
                var input = JsonSerializer.Serialize(new
                {
                    ids = batch.Select(id => new { appid = id }),
                    context = new { language = "english", country_code = "US" },
                    data_request = new
                    {
                        include_assets = true,
                        include_basic_info = true,
                        include_release = true,
                        include_reviews = true,
                        include_tag_count = 15,
                    },
                });
                using var json = await GetJsonAsync("IStoreBrowseService/GetItems/v1/", input, null, ct);
                if (!json.RootElement.GetProperty("response").TryGetProperty("store_items", out var items))
                    continue;
                foreach (var item in items.EnumerateArray())
                    if (ParseGame(item) is { } game)
                        games[game.AppId] = game;
            }
        }
        catch (Exception e) when (IsConnectionProblem(e, ct))
        {
            var known = appIds.Where(saved.ContainsKey).ToDictionary(id => id, id => saved[id]);
            if (known.Count == 0)
                throw new HttpRequestException("Steam couldn't be reached.", e);
            return (known, true);
        }

        foreach (var game in games.Values)
            saved[game.AppId] = game;
        Save(DetailsFile, saved);
        return (games, false);
    }

    /// <returns>
    /// The wishlisted app IDs, and whether the saved list had to be used because Steam was unreachable.
    /// Steam answers a private wishlist the same way as an empty one: with no items.
    /// </returns>
    public async Task<(IReadOnlyList<uint> AppIds, bool FromCache)> GetWishlistAsync(ulong steamId, CancellationToken ct)
    {
        var file = Path.Combine(AppPaths.Cache, $"wishlist-{steamId}.json");
        List<uint> appIds;
        try
        {
            var input = JsonSerializer.Serialize(new { steamid = steamId.ToString() });
            using var json = await GetJsonAsync("IWishlistService/GetWishlist/v1/", input, null, ct);
            appIds = json.RootElement.GetProperty("response").TryGetProperty("items", out var items)
                ? items.EnumerateArray().Select(i => i.GetProperty("appid").GetUInt32()).ToList()
                : [];
        }
        catch (Exception e) when (IsConnectionProblem(e, ct))
        {
            return (LoadSaved<List<uint>>(file) ?? throw new HttpRequestException("Steam couldn't be reached.", e), true);
        }

        Save(file, appIds);
        return (appIds, false);
    }

    /// <returns>Minutes played for each of the given games that the account owns.</returns>
    public async Task<Dictionary<uint, int>> GetPlaytimesAsync(
        ulong steamId, string apiKey, IReadOnlyCollection<uint> appIds, CancellationToken ct)
    {
        var input = JsonSerializer.Serialize(new
        {
            steamid = steamId.ToString(),
            include_played_free_games = true,
            appids_filter = appIds,
        });
        using var json = await GetJsonAsync("IPlayerService/GetOwnedGames/v1/", input, apiKey, ct);

        var wanted = appIds.ToHashSet();
        return json.RootElement.GetProperty("response").TryGetProperty("games", out var games)
            ? games.EnumerateArray()
                .Where(g => wanted.Contains(g.GetProperty("appid").GetUInt32()))
                .ToDictionary(
                    g => g.GetProperty("appid").GetUInt32(),
                    g => g.TryGetProperty("playtime_forever", out var p) ? p.GetInt32() : 0)
            : [];
    }

    /// <summary>
    /// Finds achievement counts one game at a time, reporting each as it arrives. Games without
    /// achievements are never reported. The last known count is used when Steam can't be reached.
    /// </summary>
    public async Task LoadAchievementsAsync(
        ulong steamId, string apiKey, IReadOnlyCollection<uint> appIds, IReadOnlySet<uint> ownedAppIds,
        Action<uint, Achievements> found, CancellationToken ct)
    {
        var saved = GetSavedAchievements(steamId);
        var loaded = await Task.WhenAll(appIds.Select(LoadOneAsync));

        foreach (var (appId, achievements) in loaded)
            if (achievements is not null)
                saved[appId] = achievements;
        Save(AchievementsFile(steamId), saved);

        async Task<(uint, Achievements?)> LoadOneAsync(uint appId)
        {
            await _achievementSlots.WaitAsync(ct);
            try
            {
                Achievements? result = null;
                if (ownedAppIds.Contains(appId))
                {
                    if (apiKey.Length > 0)
                        result = await TryAsync(() => GetProgressWithKeyAsync(steamId, apiKey, appId, ct), ct);
                    result ??= await TryAsync(() => GetPublicProgressAsync(steamId, appId, ct), ct);
                    result ??= saved.GetValueOrDefault(appId);
                }

                result ??= await TryAsync(() => GetAchievementTotalAsync(appId, ct), ct)
                    ?? saved.GetValueOrDefault(appId);
                if (result is not null)
                    found(appId, result);
                return (appId, result);
            }
            finally
            {
                _achievementSlots.Release();
            }
        }
    }

    /// <returns>The last known counts, for showing something right away.</returns>
    public Dictionary<uint, Achievements> GetSavedAchievements(ulong steamId) =>
        LoadSaved<Dictionary<uint, Achievements>>(AchievementsFile(steamId)) ?? [];

    private static string AchievementsFile(ulong steamId) =>
        Path.Combine(AppPaths.Cache, $"achievements-{steamId}.json");

    private static async Task<Achievements?> TryAsync(Func<Task<Achievements?>> load, CancellationToken ct)
    {
        try
        {
            return await load();
        }
        catch (Exception e) when (IsConnectionProblem(e, ct) || e is SteamKeyException or XmlException)
        {
            return null;
        }
    }

    private async Task<Achievements?> GetProgressWithKeyAsync(
        ulong steamId, string apiKey, uint appId, CancellationToken ct)
    {
        using var json = await SendAsync(
            $"ISteamUserStats/GetPlayerAchievements/v1/?steamid={steamId}&appid={appId}", apiKey, ct);
        return Child(Child(json.RootElement, "playerstats"), "achievements") is { ValueKind: JsonValueKind.Array } list
            && list.GetArrayLength() > 0
                ? new Achievements(
                    list.EnumerateArray().Count(a => a.GetProperty("achieved").GetInt32() == 1), list.GetArrayLength())
                : null;
    }

    /// <summary>
    /// Reads progress from the player's public Steam profile, which needs no key. Most games answer
    /// with XML, some redirect to a web page, and games without progress redirect to the profile.
    /// </summary>
    private async Task<Achievements?> GetPublicProgressAsync(ulong steamId, uint appId, CancellationToken ct)
    {
        var page = await _http.GetStringAsync(
            $"{CommunityRoot}profiles/{steamId}/stats/{appId}/achievements/?xml=1&l=english", ct);

        if (page.TrimStart('\uFEFF', ' ', '\r', '\n').StartsWith("<?xml", StringComparison.Ordinal))
        {
            var list = XDocument.Parse(page).Descendants("achievement").ToList();
            return list.Count > 0
                ? new Achievements(list.Count(a => (string?)a.Attribute("closed") == "1"), list.Count)
                : null;
        }

        return UnlockedSummary().Match(page) is { Success: true } m
            ? new Achievements(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value))
            : null;
    }

    private async Task<Achievements?> GetAchievementTotalAsync(uint appId, CancellationToken ct)
    {
        var input = JsonSerializer.Serialize(new { appid = appId, language = "english" });
        using var json = await GetJsonAsync("IPlayerService/GetGameAchievements/v1/", input, null, ct);
        return Child(Child(json.RootElement, "response"), "achievements") is { ValueKind: JsonValueKind.Array } list
            && list.GetArrayLength() > 0
                ? new Achievements(null, list.GetArrayLength())
                : null;
    }

    [GeneratedRegex(@"(\d+)\s*/\s*(\d+)\s+achievements unlocked")]
    private static partial Regex UnlockedSummary();

    /// <returns>Image bytes, or null when the image is unavailable.</returns>
    public async Task<byte[]?> GetArtAsync(string url, CancellationToken ct)
    {
        var file = Path.Combine(ArtFolder, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url)))[..32]);
        await _artSlots.WaitAsync(ct);
        try
        {
            if (File.Exists(file))
                return await File.ReadAllBytesAsync(file, ct);

            var bytes = await _http.GetByteArrayAsync(url, ct);
            WriteAtomically(file, bytes);
            return bytes;
        }
        catch (Exception e) when (IsConnectionProblem(e, ct) || e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            _artSlots.Release();
        }
    }

    public static bool IsConnectionProblem(Exception e, CancellationToken ct) =>
        e is HttpRequestException or JsonException || (e is OperationCanceledException && !ct.IsCancellationRequested);

    private Task<JsonDocument> GetJsonAsync(string method, string input, string? apiKey, CancellationToken ct) =>
        SendAsync($"{method}?input_json={Uri.EscapeDataString(input)}", apiKey, ct);

    private async Task<JsonDocument> SendAsync(string request, string? apiKey, CancellationToken ct)
    {
        var url = ApiRoot + request;
        if (apiKey is not null)
            url += $"&key={Uri.EscapeDataString(apiKey)}";

        using var response = await _http.GetAsync(url, ct);
        if (apiKey is not null && response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new SteamKeyException();
        response.EnsureSuccessStatusCode();
        return JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
    }

    private static Game? ParseGame(JsonElement item)
    {
        if (!item.TryGetProperty("appid", out var appId) || !item.TryGetProperty("name", out var name))
            return null;

        item.TryGetProperty("basic_info", out var info);
        item.TryGetProperty("assets", out var assets);
        var reviews = Child(Child(item, "reviews"), "summary_filtered");
        var developers = Child(info, "developers") is { ValueKind: JsonValueKind.Array } list
            ? string.Join(", ", list.EnumerateArray().Select(d => Text(d, "name")).Where(d => d.Length > 0))
            : "";
        var descriptors = Numbers(Child(item, "content_descriptorids"));

        return new Game(
            appId.GetUInt32(),
            name.GetString() ?? "",
            WebUtility.HtmlDecode(Text(info, "short_description")),
            developers,
            ArtUrl(assets, "library_capsule_2x") ?? ArtUrl(assets, "library_capsule"),
            ArtUrl(assets, "header"),
            descriptors.Overlaps(AdultDescriptors),
            ArtUrl(assets, "library_hero"),
            Number(Child(item, "release"), "steam_release_date") is > 0 and { } released
                ? DateTimeOffset.FromUnixTimeSeconds(released)
                : null,
            (int?)Number(reviews, "review_score") is > 0 and { } score ? score : null,
            (int?)Number(reviews, "percent_positive"),
            StoreCatalog.GenresFor(Numbers(Child(item, "tags"), "tagid")),
            StoreCatalog.ModesFor(Numbers(Child(Child(item, "categories"), "supported_player_categoryids"))),
            descriptors.Overlaps(SuggestiveDescriptors));
    }

    private static long? Number(JsonElement element, string property) =>
        Child(element, property) is { ValueKind: JsonValueKind.Number } child ? child.GetInt64() : null;

    private static HashSet<int> Numbers(JsonElement list, string? property = null) =>
        list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Select(e => (property is null ? e : e.GetProperty(property)).GetInt32()).ToHashSet()
            : [];

    private static string? ArtUrl(JsonElement assets, string kind)
    {
        var format = Text(assets, "asset_url_format");
        var file = Text(assets, kind);
        return format.Length > 0 && file.Length > 0 ? ArtRoot + format.Replace("${FILENAME}", file) : null;
    }

    private static JsonElement Child(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var child) ? child : default;

    private static string Text(JsonElement element, string property) =>
        Child(element, property) is { ValueKind: JsonValueKind.String } child ? child.GetString() ?? "" : "";

    private static T? LoadSaved<T>(string file) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(file));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private static void Save<T>(string file, T value)
    {
        try
        {
            WriteAtomically(file, JsonSerializer.SerializeToUtf8Bytes(value));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // The cache only helps when offline; carry on without it.
        }
    }

    private static void WriteAtomically(string file, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temporary = $"{file}.{Guid.NewGuid():N}.tmp";
        File.WriteAllBytes(temporary, bytes);
        File.Move(temporary, file, overwrite: true);
    }
}
