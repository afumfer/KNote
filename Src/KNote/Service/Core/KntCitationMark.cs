using System.Threading.Tasks;
using KNote.Model;

namespace KNote.Service.Core;

/// <summary>
/// The mark of the citations of the notes of a repository (NOTE_CITATION_MARK, scope SYSTEM; NoteCitationLinker): "#" without the row,
/// or the one an Admin chose (KntSystemValueSaveCitationMarkAsyncCommand), e.g. KN# where #123 are tickets of another program. Read
/// from the database each time it is needed (the mentions, the summaries, what the AI receives): another app may have changed it. It
/// also keeps the repository's RepositoryRef up to date, which ClientWin's viewers read.
/// </summary>
internal static class KntCitationMark
{
    public static async Task<string> ReadAsync(IKntService service)
    {
        var res = await service.Repository.SystemValues.GetAsync(KntConst.SystemScope, KntConst.NoteCitationMarkKey);
        var mark = NoteCitationLinker.NormalizeMark(res.IsValid ? res.Entity?.Value : null);
        if (service.RepositoryRef != null)
            service.RepositoryRef.CitationMark = mark;
        return mark;
    }
}
