namespace LibraryDisplayer.Models;

/// <param name="Unlocked">Null when only the game's total is known, such as for a wishlisted game.</param>
public sealed record Achievements(int? Unlocked, int Total);
