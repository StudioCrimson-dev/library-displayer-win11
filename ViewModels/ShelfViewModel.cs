using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;

namespace LibraryDisplayer.ViewModels;

public partial class ShelfViewModel : ViewModelBase
{
    private IReadOnlyList<GameViewModel> _games;

    public ShelfViewModel(string name, IReadOnlyList<GameViewModel> games)
    {
        Name = name;
        _games = games;
        VisibleGames = games;
    }

    public string Name { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountText), nameof(HasGames))]
    public partial IReadOnlyList<GameViewModel> VisibleGames { get; private set; }

    public string CountText => Format.GameCount(VisibleGames.Count);
    public bool HasGames => VisibleGames.Count > 0;

    public void Remove(GameViewModel game) => _games = _games.Where(g => g != game).ToList();

    public void Arrange(string search, bool mostPlayedFirst)
    {
        var matches = _games.Where(g => g.Name.Contains(search, StringComparison.OrdinalIgnoreCase));
        var byName = matches.OrderBy(g => g.Name, StringComparer.InvariantCultureIgnoreCase);
        VisibleGames = (mostPlayedFirst ? byName.OrderByDescending(g => g.MinutesPlayed) : byName).ToList();
    }
}
