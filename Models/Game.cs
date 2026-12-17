using System;
using System.Collections.Generic;

namespace LibraryDisplayer.Models;

/// <param name="IsSuggestive">Has at least some nudity or sexual content, so it is never featured in the spotlight.</param>
/// <param name="ReviewScore">Steam's 1 to 9 rating, which accounts for how many people reviewed the game.</param>
public sealed record Game(
    uint AppId,
    string Name,
    string Description,
    string Developer,
    string? CoverUrl,
    string? HeaderUrl,
    bool IsAdult,
    string? HeroUrl = null,
    DateTimeOffset? Released = null,
    int? ReviewScore = null,
    int? PositivePercent = null,
    IReadOnlyList<string>? Genres = null,
    PlayerModes Players = PlayerModes.None,
    bool IsSuggestive = false);

[Flags]
public enum PlayerModes
{
    None = 0,
    SinglePlayer = 1,
    Multiplayer = 2,
    CoOp = 4,
    SameScreen = 8,
}
