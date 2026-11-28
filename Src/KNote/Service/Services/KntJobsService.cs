using System.Collections.Generic;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Interfaces;
using KNote.Service.ServicesCommands;

namespace KNote.Service.Services;

public class KntJobsService : KntServiceBase, IKntJobsService
{
    public KntJobsService(IKntService service) : base(service)
    {

    }

    public async Task<Result<JobsSettingsDto>> GetSettingsAsync() =>
        await ExecuteCommand(new KntJobsGetSettingsAsyncCommand(Service));

    public async Task<Result<JobsSettingsDto>> SaveSettingsAsync(JobsSettingsDto settings) =>
        await ExecuteCommand(new KntJobsSaveSettingsAsyncCommand(Service, settings));

    public async Task<Result<List<JobStateDto>>> GetStatesAsync() =>
        await ExecuteCommand(new KntJobsGetStatesAsyncCommand(Service));
}
