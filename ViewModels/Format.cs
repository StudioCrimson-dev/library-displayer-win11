using System.Globalization;
using System.Linq;
using LibraryDisplayer.Models;

namespace LibraryDisplayer.ViewModels;

public static class Format
{
    public static string GameCount(int count) => count == 1 ? "1 game" : $"{count} games";

    public static string Achievements(Achievements achievements)
    {
        var total = achievements.Total == 1 ? "1 achievement" : $"{achievements.Total} achievements";
        return achievements.Unlocked switch
        {
            null => total,
            { } unlocked when unlocked >= achievements.Total => $"All {total}",
            { } unlocked => $"{unlocked} of {total}",
        };
    }

    public static string Players(PlayerModes modes)
    {
        (PlayerModes Mode, string Text)[] names =
        [
            (PlayerModes.SinglePlayer, "Single-player"),
            (PlayerModes.Multiplayer, "multiplayer"),
            (PlayerModes.CoOp, "co-op"),
            (PlayerModes.SameScreen, "same screen"),
        ];
        var text = string.Join(", ", names.Where(n => modes.HasFlag(n.Mode)).Select(n => n.Text));
        return text.Length > 0 ? char.ToUpperInvariant(text[0]) + text[1..] : "";
    }

    public static string Playtime(int minutes) => minutes switch
    {
        0 => "Not played yet",
        < 60 => $"{minutes} min played",
        < 600 => string.Create(CultureInfo.InvariantCulture, $"{minutes / 60.0:0.#} hours played"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{minutes / 60:N0} hours played"),
    };
}
