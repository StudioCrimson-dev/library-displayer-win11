using System;
using System.IO;

namespace LibraryDisplayer.Services;

/// <summary>
/// Settings go in %APPDATA%\Library Displayer and the cache in %LOCALAPPDATA%\Library Displayer.
/// Both are private to the signed-in Windows user.
/// </summary>
public static class AppPaths
{
    private const string AppFolder = "Library Displayer";

    public static string Config { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppFolder);

    public static string Cache { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppFolder);
}
