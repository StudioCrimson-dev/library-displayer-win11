using System.Collections.Generic;

namespace LibraryDisplayer.ViewModels;

/// <summary>A named row of games, already filtered and sorted.</summary>
public sealed record ShelfViewModel(string Name, IReadOnlyList<GameViewModel> VisibleGames)
{
    public string CountText => Format.GameCount(VisibleGames.Count);
}
