using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Client.AppStoreService.ClientDataServices;

public interface ISystemValueWebApiService
{
    // The name of the repository (DB_REPOSITORYNAME), readable without signing in.
    // cancellationToken: the caller no longer wants the answer; see BaseService.SendAsync.
    Task<Result<string>> GetRepositoryNameAsync(CancellationToken cancellationToken = default);

    // The mark of the note citations of the repository (NOTE_CITATION_MARK, see NoteCitationLinker), readable without
    // signing in. Kept once read; "#" (the default) while it cannot be read, and then it is read again the next time.
    Task<string> GetCitationMarkAsync();

    // The mark read from the server now (an error if it cannot be read); kept as GetCitationMarkAsync's.
    Task<Result<string>> LoadCitationMarkAsync();

    // The session's repository changed (signed in, out or in another one): its mark is read again.
    void ForgetCitationMark();

    // Admin: a new mark ("#" or 1 to 4 letters followed by "#").
    Task<Result<RepositoryInfoDto>> SaveCitationMarkAsync(string mark);
}
