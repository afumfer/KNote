using KNote.Model;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Core;

/// <summary>
/// A choice of the catalog repository in the Options dialog: where the templates, code snippets, prompts and assistants are looked for
/// (RepositoriesConfig.Assistant, Store.GetAssistantServiceRef). A null Repository is none: the one of each note.
/// </summary>
public record CatalogRepositoryOption(RepositoryRef Repository, string Text = "")
{
    public static string NoneText => WinTexts.CatalogRepositoryOption_NoneTheRepositoryOfEachNote;

    /// <summary>The one configured, as it is in the settings ("not configured" is there a RepositoryRef without connection).</summary>
    public static CatalogRepositoryOption Of(AppUserSettings settings) =>
        new(string.IsNullOrEmpty(settings.Repositories.Assistant?.ConnectionString) ? null : settings.Repositories.Assistant);

    /// <summary>
    /// None, the linked repositories and, if it isn't one of them (it was written in the configuration file, or its link was removed), the
    /// one configured. Its option always has the RepositoryRef of the settings, so that choosing it again is not a change.
    /// </summary>
    public static List<CatalogRepositoryOption> All(AppUserSettings settings, IEnumerable<RepositoryRef> linkedRepositories)
    {
        var current = Of(settings).Repository;
        var options = new List<CatalogRepositoryOption> { new(null, NoneText) };
        options.AddRange(linkedRepositories.Select(r => new CatalogRepositoryOption(IsSame(r, current) ? current : r, r.Name)));

        if (current != null && !options.Any(o => ReferenceEquals(o.Repository, current)))
            options.Add(IsOpen(current) ? new(current, string.Format(WinTexts.CatalogRepositoryOption_NotLinked, current.Name)) : new(current, string.Format(WinTexts.CatalogRepositoryOption_NotAvailable, current.GetDefaultName())));

        return options;
    }

    public override string ToString() => Text;

    // The id is in the database: without opening it, only the connection can be compared.
    private static bool IsSame(RepositoryRef linked, RepositoryRef current) => current != null
        && (IsOpen(current) ? linked.RepositoryId == current.RepositoryId : linked.ConnectionString == current.ConnectionString);

    private static bool IsOpen(RepositoryRef repository) => repository.RepositoryId != Guid.Empty;
}
