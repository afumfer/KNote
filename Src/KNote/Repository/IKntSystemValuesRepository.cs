using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Repository;

public interface IKntSystemValuesRepository : IDisposable
{
    Task<Result<List<SystemValueDto>>> GetAllAsync();
    Task<Result<SystemValueDto>> GetAsync(string scope, string key);
    Task<Result<SystemValueDto>> GetAsync(Guid id);
    Task<Result<SystemValueDto>> AddAsync(SystemValueDto entityInfo);
    Task<Result<SystemValueDto>> UpdateAsync(SystemValueDto entityInfo);
    Task<Result> DeleteAsync(Guid id);

    /// <summary>
    /// Compare and swap (the table of the background jobs, JOBS/STATE): writes value only if the one stored is still expected (with
    /// expected null, only if there is none). False if another one wrote first, also when two create the same key at once (the unique
    /// index of Scope + Key): the caller reads it again and decides again.
    /// </summary>
    Task<Result<bool>> TryReplaceAsync(string scope, string key, string expected, string value);
}

