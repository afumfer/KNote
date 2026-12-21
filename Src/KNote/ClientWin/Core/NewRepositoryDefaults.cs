using System.Data.Common;
using KNote.Model;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Core;

/// <summary>What KNote proposes for a new repository with a given name (NewRepositoryDefaults.For).</summary>
public record NewRepositoryProposal(string DataFolder, string DatabaseFile, string ResourcesFolder, string SqlDatabase);

/// <summary>
/// The default values of a new repository: its Sqlite file in the Data folder of the user's data folder (AppUserDataPath) and its resources
/// in a folder of its own in Resources, both named after the repository and never after something that already exists.
/// It only looks at the disk: the folders are created when the repository is (RepositoryEditorCtrl.SaveModel).
/// </summary>
public class NewRepositoryDefaults(string userDataFolder, IEnumerable<RepositoryRef> linkedRepositories)
{
    public const string ResourcesContainer = "KntCntResources";
    private static string DefaultName => WinTexts.NewRepositoryDefaults_NewRepository;
    private const int MaxFileNameLength = 60;

    private readonly string _userDataFolder = Path.GetFullPath(userDataFolder);
    private readonly List<RepositoryRef> _linked = linkedRepositories.ToList();

    /// <summary>A name that no linked repository has.</summary>
    public string Name => FirstFree(DefaultName, " ", name => !_linked.Any(r => string.Equals(r.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase)));

    /// <summary>The SQL Server of the first linked repository that is in one, or empty.</summary>
    public string SqlServer => _linked.Where(r => r.Provider == "Microsoft.Data.SqlClient").Select(r => DataSourceOf(r.ConnectionString))
        .FirstOrDefault(server => !string.IsNullOrWhiteSpace(server)) ?? "";

    /// <summary>What is proposed for a name, with the Sqlite file in databaseFolder (null: the Data folder).</summary>
    public NewRepositoryProposal For(string name, string databaseFolder = null)
    {
        var dataFolder = Path.Combine(_userDataFolder, "Data");
        var resourcesFolder = Path.Combine(_userDataFolder, "Resources");
        var fileName = FileNameOf(name);

        // The same name for both, so that they are seen to be of the same repository.
        var free = FirstFree(fileName, "_", n => !File.Exists(Path.Combine(databaseFolder ?? dataFolder, n + ".db")) && IsMissingOrEmpty(Path.Combine(resourcesFolder, n)));

        return new NewRepositoryProposal(dataFolder, free + ".db", Path.Combine(resourcesFolder, free), "KNote_" + fileName);
    }

    // Only letters, digits, "-" and "_": the name goes in paths, in a connection string (no ";" nor "=") and in SQL Server.
    private static string FileNameOf(string name)
    {
        var fileName = new string((name ?? "").Trim().Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_').Take(MaxFileNameLength).ToArray()).Trim('_');
        return fileName.Length == 0 ? WinTexts.NewRepositoryDefaults_Repository : fileName;
    }

    private static string FirstFree(string name, string separator, Func<string, bool> isFree)
    {
        var free = name;
        for (var i = 2; !isFree(free); i++)
            free = $"{name}{separator}{i}";
        return free;
    }

    // An empty one is what is left of a repository that could not be created.
    private static bool IsMissingOrEmpty(string folder) => !Directory.Exists(folder) || !Directory.EnumerateFileSystemEntries(folder).Any();

    private static string DataSourceOf(string connectionString)
    {
        try
        {
            var values = new DbConnectionStringBuilder { ConnectionString = connectionString };
            return values.TryGetValue("Data Source", out var server) || values.TryGetValue("Server", out server) ? server?.ToString()?.Trim() : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
