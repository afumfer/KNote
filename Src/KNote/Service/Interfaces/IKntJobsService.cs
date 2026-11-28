using System.Collections.Generic;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Jobs;

namespace KNote.Service.Interfaces;

/// <summary>
/// The table of the background jobs of the repository (KNote's job engine, SystemValues scope JOBS): the settings of its periodic jobs
/// and how each one is. The state is written only by the engine (Service/Jobs/KntJobsState), never with these commands.
/// </summary>
public interface IKntJobsService
{
    /// <summary>The settings saved (a job that is not in them has its defaults; none saved: empty). Guest.</summary>
    Task<Result<JobsSettingsDto>> GetSettingsAsync();

    /// <summary>Keeps the settings, validated, and notes them in the history with their values. Admin.</summary>
    Task<Result<JobsSettingsDto>> SaveSettingsAsync(JobsSettingsDto settings);

    /// <summary>The state of each periodic job of the repository: its last run, when it is due and who keeps it. Guest.</summary>
    Task<Result<List<JobStateDto>>> GetStatesAsync();
}
