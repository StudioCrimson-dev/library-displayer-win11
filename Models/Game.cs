namespace LibraryDisplayer.Models;

public sealed record Game(
    uint AppId,
    string Name,
    string Description,
    string Developer,
    string? CoverUrl,
    string? HeaderUrl,
    bool IsAdult);
