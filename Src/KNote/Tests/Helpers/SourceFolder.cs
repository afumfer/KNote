namespace KNote.Tests;

/// <summary>
/// The folder of KNote's sources (the one with KNote.slnx), found from the tests' output folder: for the tests that check files of
/// the sources themselves (the resources of the interface, Directory.Build.props).
/// </summary>
public static class SourceFolder
{
    public static string Root { get; } = Find();

    private static string Find()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "KNote.slnx")))
                return folder.FullName;
        }
        throw new InvalidOperationException($"KNote.slnx was not found above {AppContext.BaseDirectory}.");
    }
}
