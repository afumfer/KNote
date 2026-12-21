using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Jobs;
using KNote.Service.Resources;

namespace KNote.Service.ServicesCommands;

// The table of the background jobs of the repository (KNote's job engine, J2, J11): SystemValues, scope JOBS, protected (the generic
// commands of SystemValues do not touch it). The settings are the Admin's and go into the history with their values; the state is
// only the engine's (KntJobsState) and is never noted.

/// <summary>The settings of the periodic jobs of the repository, as they are saved (none: empty, every job with its defaults).</summary>
[KntAuthorize(EnumRoles.Guest)]
public class KntJobsGetSettingsAsyncCommand : KntCommandServiceBase<Result<JobsSettingsDto>>
{
    public KntJobsGetSettingsAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<JobsSettingsDto>> Execute() =>
        new Result<JobsSettingsDto>(await KntJobsState.ReadSettingsAsync(Service));
}

/// <summary>Keeps the settings of the periodic jobs (Admin), validated, and notes the change in the history with its values.</summary>
[KntAuthorize(EnumRoles.Admin)]
public class KntJobsSaveSettingsAsyncCommand : KntCommandServiceBase<JobsSettingsDto, Result<JobsSettingsDto>>
{
    public KntJobsSaveSettingsAsyncCommand(IKntService service, JobsSettingsDto settings) : base(service, settings)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null)
            result.AddErrorMessage(ServiceTexts.Jobs_TheSettingsOfTheBackgroundJobs);
        else if (Param.GetErrorMessage() is string error)
            result.AddErrorMessage(error);
        return result;
    }

    public override async Task<Result<JobsSettingsDto>> Execute()
    {
        var result = new Result<JobsSettingsDto>();
        var settings = new JobsSettingsDto
        {
            Jobs = Param.Jobs.Select(j => { var copy = j.Copy(); copy.Kind = copy.Kind.Trim(); return copy; })
                .OrderBy(j => j.Kind, StringComparer.OrdinalIgnoreCase).ToList()
        };
        var before = await KntJobsState.ReadSettingsAsync(Service);
        var stored = await Repository.SystemValues.GetAsync(KntConst.JobsScope, KntConst.JobsSettingsKey);

        var saved = stored.IsValid && stored.Entity != null
            ? await Repository.SystemValues.UpdateAsync(new SystemValueDto
            {
                SystemValueId = stored.Entity.SystemValueId, Scope = KntConst.JobsScope, Key = KntConst.JobsSettingsKey, Value = settings.ToJson()
            })
            : await Repository.SystemValues.AddAsync(new SystemValueDto
            {
                SystemValueId = Guid.NewGuid(), Scope = KntConst.JobsScope, Key = KntConst.JobsSettingsKey, Value = settings.ToJson()
            });
        if (!saved.IsValid)
        {
            result.AddErrors(saved);
            return result;
        }

        await KntHistory.NoteStructureAsync(Service, HistoryEntities.SystemValue,
            HistoryRules.SettingId(KntConst.JobsScope, KntConst.JobsSettingsKey), KntHistory.JobsSettingsTitle,
            StructureChangeDescriber.JobsSettings(before, settings));
        result.Entity = settings;
        return result;
    }
}

/// <summary>The state of each periodic job of the repository (its last run, when it is due, who keeps it), as the engine left it.</summary>
[KntAuthorize(EnumRoles.Guest)]
public class KntJobsGetStatesAsyncCommand : KntCommandServiceBase<Result<List<JobStateDto>>>
{
    public KntJobsGetStatesAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<List<JobStateDto>>> Execute() =>
        new Result<List<JobStateDto>>(await KntJobsState.ReadStatesAsync(Service));
}
