using System.Collections.Generic;
using System.Linq;
using LibraryDisplayer.Models;

namespace LibraryDisplayer.Services;

/// <summary>Turns Steam's store tag and category IDs into the genres and player modes the app offers.</summary>
public static class StoreCatalog
{
    // Deliberately a fixed list: players choose Steam's tags, and some aren't fit for a classroom.
    private static readonly (string Name, int[] Tags)[] Genres =
    [
        ("Action", [19]),
        ("Adventure", [21]),
        ("Card game", [1666, 32322]),
        ("Casual", [597]),
        ("City builder", [4328]),
        ("Creative tool", [84, 87, 8013]),
        ("Fighting", [1743]),
        ("Horror", [1667]),
        ("Idle", [615955]),
        ("Open world", [1695]),
        ("Platformer", [1625]),
        ("Puzzle", [1664]),
        ("Racing and driving", [699, 1644]),
        ("Roguelike", [1716, 3959, 42804]),
        ("RPG", [122]),
        ("Sandbox", [3810]),
        ("Shooter", [1774, 1663]),
        ("Simulation", [599]),
        ("Sports", [701]),
        ("Strategy", [9]),
        ("Survival", [1662]),
        ("Visual novel", [3799]),
    ];

    private static readonly (PlayerModes Mode, int[] Categories)[] Modes =
    [
        (PlayerModes.SinglePlayer, [2]),
        (PlayerModes.Multiplayer, [1, 20, 27, 36, 49]),
        (PlayerModes.CoOp, [9, 38, 39, 48]),
        (PlayerModes.SameScreen, [24, 37, 39]),
    ];

    public static IReadOnlyList<string> GenresFor(IReadOnlyCollection<int> tags) =>
        Genres.Where(g => g.Tags.Any(tags.Contains)).Select(g => g.Name).ToList();

    public static PlayerModes ModesFor(IReadOnlyCollection<int> categories) =>
        Modes.Where(m => m.Categories.Any(categories.Contains))
            .Aggregate(PlayerModes.None, (all, m) => all | m.Mode);
}
