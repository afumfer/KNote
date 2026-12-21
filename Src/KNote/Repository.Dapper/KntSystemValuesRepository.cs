using System.Data.Common;
using System.Reflection;
using Dapper;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Model.Resources;

namespace KNote.Repository.Dapper;

public class KntSystemValuesRepository : KntRepositoryDapperBase, IKntSystemValuesRepository
{        
    public KntSystemValuesRepository(DbConnection singletonConnection, RepositoryRef repositoryRef) 
        : base(singletonConnection, repositoryRef)
    {
    }

    public KntSystemValuesRepository(RepositoryRef repositoryRef)
            : base(repositoryRef)
    {
    }

    public async Task<Result<List<SystemValueDto>>> GetAllAsync()
    {
        try
        {
            var result = new Result<List<SystemValueDto>>();

            var db = GetOpenConnection();

            var sql = @"SELECT SystemValueId, Scope, [Key], [Value] FROM [SystemValues] ORDER BY Scope, [Key];";
            var entity = await db.QueryAsync<SystemValueDto>(sql.ToString(), new { });
            result.Entity = entity.ToList();

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<SystemValueDto>> GetAsync(string scope, string key)
    {
        try
        {
            var result = new Result<SystemValueDto>();

            var db = GetOpenConnection();

            var sql = @"SELECT  SystemValueId, Scope, [Key], [Value] FROM [SystemValues] 
                    WHERE Scope = @Scope and [Key] = @Key ";
            var entity = await db.QueryFirstOrDefaultAsync<SystemValueDto>(sql.ToString(), new { Scope = scope, Key = key });
            if (entity == null)
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotFound);
            result.Entity = entity;

            await CloseIsTempConnection(db);
    
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<SystemValueDto>> GetAsync(Guid id)
    {
        try
        {
            var result = new Result<SystemValueDto>();

            var db = GetOpenConnection();

            var sql = @"SELECT  SystemValueId, Scope, [Key], [Value] FROM [SystemValues]
                    WHERE SystemValueId = @Id ";
            var entity = await db.QueryFirstOrDefaultAsync<SystemValueDto>(sql.ToString(), new { Id = id });
            if (entity == null)
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotFound);
            result.Entity = entity;

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<SystemValueDto>> AddAsync(SystemValueDto entity)
    {
        try
        {
            var result = new Result<SystemValueDto>();

            var db = GetOpenConnection();

            var sql = @"INSERT INTO SystemValues (SystemValueId, Scope, [Key], [Value])
                        VALUES (@SystemValueId, @Scope, @Key, @Value)";
            var r = await db.ExecuteAsync(sql.ToString(),
                new { entity.SystemValueId, entity.Scope, entity.Key, entity.Value });
            if (r == 0)
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotInserted);
            result.Entity = entity;

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex) when (ex.IsUniqueConstraintViolation())
        {
            // Scope+Key has a unique index; a concurrent caller inserted this key first. Let
            // callers (e.g. KntService.SaveSystemVariable) tell this apart from other failures and
            // retry as an update instead of a generic, unactionable KntRepositoryException.
            throw new KntUniqueConstraintViolationException($"KNote repository error. A system value already exists for scope '{entity.Scope}', key '{entity.Key}'. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<SystemValueDto>> UpdateAsync(SystemValueDto entity)
    {
        try
        {
            var result = new Result<SystemValueDto>();

            var db = GetOpenConnection();

            var sql = @"UPDATE SystemValues SET                     
                    Scope = @Scope, 
                    [Key] = @Key, 
                    [Value] = @Value
                WHERE SystemValueId = @SystemValueId";
            var r = await db.ExecuteAsync(sql.ToString(),
                new { entity.SystemValueId, entity.Scope, entity.Key, entity.Value });
            if (r == 0)
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotUpdated);
            result.Entity = entity;

            await CloseIsTempConnection(db);
        
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result<bool>> TryReplaceAsync(string scope, string key, string expected, string value)
    {
        try
        {
            var result = new Result<bool>();

            var db = GetOpenConnection();

            var sql = expected == null
                ? @"INSERT INTO SystemValues (SystemValueId, Scope, [Key], [Value]) VALUES (@SystemValueId, @Scope, @Key, @Value)"
                : @"UPDATE SystemValues SET [Value] = @Value WHERE Scope = @Scope AND [Key] = @Key AND [Value] = @Expected";
            try
            {
                var r = await db.ExecuteAsync(sql, new { SystemValueId = Guid.NewGuid(), Scope = scope, Key = key, Value = value, Expected = expected });
                result.Entity = r == 1;
            }
            catch (Exception ex) when (expected == null && ex.IsUniqueConstraintViolation())
            {
                // Another one created it first.
                result.Entity = false;
            }

            await CloseIsTempConnection(db);

            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }

    public async Task<Result> DeleteAsync(Guid id)
    {
        try
        {
            var result = new Result();

            var db = GetOpenConnection();

            var sql = @"DELETE FROM SystemValues WHERE SystemValueId = @Id";
            var r = await db.ExecuteAsync(sql.ToString(), new { Id = id });
            if (r == 0)
                result.AddErrorMessage(KntTexts.FolderRepository_EntityNotDeleted);

            await CloseIsTempConnection(db);
            
            return result;
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }
    }
}

