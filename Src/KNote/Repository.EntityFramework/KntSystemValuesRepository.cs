using KNote.Model;
using KNote.Model.Dto;
using KNote.Repository.EntityFramework.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

namespace KNote.Repository.EntityFramework;

public class KntSystemValuesRepository : KntRepositoryEFBase, IKntSystemValuesRepository
{        

    public KntSystemValuesRepository(KntDbContext singletonContext, RepositoryRef repositoryRef)
        : base(singletonContext, repositoryRef)
    {
    }

    public KntSystemValuesRepository(RepositoryRef repositoryRef)
        : base(repositoryRef)
    {
    }

    public async Task<Result<List<SystemValueDto>>> GetAllAsync()
    {
        var result = new Result<List<SystemValueDto>>();

        try
        {
            var ctx = GetOpenConnection();
            var systemValues = new GenericRepositoryEF<KntDbContext, SystemValue>(ctx);

            var resRep = await systemValues.GetAllAsync();
            result.Entity = resRep.Entity?.Select(sv => sv.GetSimpleDto<SystemValueDto>()).ToList();
            result.AddListErrorMessage(resRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }

        return result;
    }

    public async Task<Result<SystemValueDto>> GetAsync(string scope, string key)
    {
        var result = new Result<SystemValueDto>();

        try
        {
            var ctx = GetOpenConnection();
            var systemValues = new GenericRepositoryEF<KntDbContext, SystemValue>(ctx);

            var resRep = await systemValues.GetAsync(sv => sv.Scope == scope && sv.Key == key);
            result.Entity = resRep.Entity?.GetSimpleDto<SystemValueDto>();
            result.AddListErrorMessage(resRep.ListErrorMessage);
            

            await CloseIsTempConnection(ctx);
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }

        return result;
    }

    public async Task<Result<SystemValueDto>> GetAsync(Guid id)
    {
        var result = new Result<SystemValueDto>();

        try
        {
            var ctx = GetOpenConnection();
            var systemValues = new GenericRepositoryEF<KntDbContext, SystemValue>(ctx);

            var resRep = await systemValues.GetAsync((object)id);
            result.Entity = resRep.Entity?.GetSimpleDto<SystemValueDto>();
            result.AddListErrorMessage(resRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }

        return result;
    }

    public async Task<Result<SystemValueDto>> AddAsync(SystemValueDto entity)
    {
        var result = new Result<SystemValueDto>();

        try
        {
            var ctx = GetOpenConnection();
            var systemValues = new GenericRepositoryEF<KntDbContext, SystemValue>(ctx);

            var newEntity = new SystemValue();
            newEntity.SetSimpleDto(entity);

            var resGenRep = await systemValues.AddAsync(newEntity);

            result.Entity = resGenRep.Entity?.GetSimpleDto<SystemValueDto>();
            result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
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

        return result;
    }

    public async Task<Result<SystemValueDto>> UpdateAsync(SystemValueDto entity)
    {
        var result = new Result<SystemValueDto>();
        var resGenRep = new Result<SystemValue>();

        try
        {
            var ctx = GetOpenConnection();
            var systemValues = new GenericRepositoryEF<KntDbContext, SystemValue>(ctx);

            var resGenRepGet = await systemValues.GetAsync(entity.SystemValueId);
            SystemValue entityForUpdate;

            if (resGenRepGet.IsValid)
            {
                entityForUpdate = resGenRepGet.Entity;
                entityForUpdate.SetSimpleDto(entity);
                resGenRep = await systemValues.UpdateAsync(entityForUpdate);
            }
            else
            {
                resGenRep.Entity = null;
                resGenRep.AddErrorMessage("Can't find entity for update.");
            }

            result.Entity = resGenRep.Entity?.GetSimpleDto<SystemValueDto>();
            result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }

        return result;
    }

    public async Task<Result<bool>> TryReplaceAsync(string scope, string key, string expected, string value)
    {
        var result = new Result<bool>();

        try
        {
            var ctx = GetOpenConnection();

            if (expected == null)
            {
                var entity = new SystemValue { SystemValueId = Guid.NewGuid(), Scope = scope, Key = key, Value = value };
                try
                {
                    ctx.SystemValues.Add(entity);
                    result.Entity = await ctx.SaveChangesAsync() == 1;
                }
                catch (Exception ex) when (ex.IsUniqueConstraintViolation())
                {
                    // Another one created it first.
                    ctx.Entry(entity).State = EntityState.Detached;
                    result.Entity = false;
                }
            }
            else
                result.Entity = await ctx.SystemValues
                    .Where(sv => sv.Scope == scope && sv.Key == key && sv.Value == expected)
                    .ExecuteUpdateAsync(s => s.SetProperty(sv => sv.Value, value)) == 1;

            await CloseIsTempConnection(ctx);
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }

        return result;
    }

    public async Task<Result> DeleteAsync(Guid id)
    {
        var result = new Result();

        try
        {
            var ctx = GetOpenConnection();
            var systemValues = new GenericRepositoryEF<KntDbContext, SystemValue>(ctx);

            var resGenRep = await systemValues.DeleteAsync(id);
            if (!resGenRep.IsValid)
                result.AddListErrorMessage(resGenRep.ListErrorMessage);

            await CloseIsTempConnection(ctx);
        }
        catch (Exception ex)
        {
            throw new KntRepositoryException($"KNote repository error. ({MethodBase.GetCurrentMethod().DeclaringType})", ex);
        }

        return result;
    }
}
