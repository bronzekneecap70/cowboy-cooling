using System.IO;

namespace CowboyCooling.App.Services;

/// <summary>The program's own folder in %LOCALAPPDATA%. Settings and downloaded data stay on this PC.</summary>
public static class AppData
{
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CowboyCooling");
}
