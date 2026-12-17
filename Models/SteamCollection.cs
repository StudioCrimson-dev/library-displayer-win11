using System.Collections.Generic;

namespace LibraryDisplayer.Models;

/// <param name="IsDynamic">
/// Steam fills dynamic collections from a filter and only stores manually added games,
/// so <paramref name="AppIds"/> may be incomplete for them.
/// </param>
public sealed record SteamCollection(string Id, string Name, IReadOnlyList<uint> AppIds, bool IsDynamic);
