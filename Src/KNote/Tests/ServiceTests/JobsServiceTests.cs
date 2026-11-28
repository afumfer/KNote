using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Tests.Helpers;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// IKntService.Jobs (KNote's job engine, the table of the background jobs in SystemValues JOBS): the settings (any user reads them, the
/// Admin keeps them, validated and noted in the history with their values), the states, and the scope JOBS out of the reach of the
/// generic commands of SystemValues. Dapper and EF.
/// </summary>
[TestClass]
public class JobsServiceTests
{
    private RepositoryTestDatabase db = null!;
    private KntService service = null!;

    private void Open(string orm)
    {
        db = new RepositoryTestDatabase();
        service = new KntService(db.CreateRepository(orm), activateMessageBroker: false)
        {
            UserIdentityName = "armando",
            HistoryOrigin = EnumHistoryOrigin.Desktop
        };
    }

    [TestCleanup]
    public void TestCleanup()
    {
        service?.Dispose();
        db?.Dispose();
    }

    private static JobsSettingsDto Settings(bool enabled, int minutes) => new()
    {
        Jobs = { new JobSettingsDto { Kind = "SemanticIndex", Enabled = enabled, Schedule = new JobScheduleDto { EveryMinutes = minutes } } }
    };

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task TheSettings_AreEmptyAtFirst_AndKeptWithTheirValuesInTheHistory(string orm)
    {
        Open(orm);
        Assert.AreEqual(0, (await service.Jobs.GetSettingsAsync()).Entity.Jobs.Count, "none saved: every job with its defaults");

        Assert.IsTrue((await service.Jobs.SaveSettingsAsync(Settings(true, 15))).IsValid);
        var saved = await service.Jobs.SaveSettingsAsync(Settings(false, 30));

        Assert.IsTrue(saved.IsValid, saved.ErrorMessage);
        var read = (await service.Jobs.GetSettingsAsync()).Entity.Jobs.Single();
        Assert.AreEqual(("SemanticIndex", false, 30), (read.Kind, read.Enabled, read.Schedule.EveryMinutes));
        var row = (await service.Repository.History.GetEntityHistoryAsync(HistoryEntities.SystemValue,
            HistoryRules.SettingId(KntConst.JobsScope, KntConst.JobsSettingsKey))).Entity.Single();
        // The two saves of a session in one row, from the first value to the last (H5); a job not saved before had no schedule here.
        Assert.AreEqual(KntHistory.JobsSettingsTitle, row.EntityTitle);
        StringAssert.Contains(row.RegistryMessage, "SemanticIndex · Enabled: Yes → No");
        StringAssert.Contains(row.RegistryMessage, "SemanticIndex · Schedule: (none) → every 30 min");
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task SettingsNotValid_AreNotKept(string orm)
    {
        Open(orm);

        var twice = new JobsSettingsDto { Jobs = { Settings(true, 15).Jobs[0], Settings(false, 20).Jobs[0] } };
        var noSchedule = new JobsSettingsDto { Jobs = { new JobSettingsDto { Kind = "HistoryPurge", Schedule = new JobScheduleDto() } } };

        StringAssert.Contains((await service.Jobs.SaveSettingsAsync(twice)).ErrorMessage, "twice");
        StringAssert.Contains((await service.Jobs.SaveSettingsAsync(noSchedule)).ErrorMessage, "HistoryPurge");
        Assert.AreEqual(0, (await service.Jobs.GetSettingsAsync()).Entity.Jobs.Count);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task OnlyAnAdmin_KeepsThem_AndAGuestReadsThem(string orm)
    {
        Open(orm);
        Assert.IsTrue((await service.Repository.Users.AddAsync(new UserDto
        {
            UserId = Guid.NewGuid(), UserName = "manager", EMail = "manager@knote.tests", FullName = "Manager", RoleDefinition = "ProjectManager"
        })).IsValid);
        service.UserIdentityName = "manager";
        service.EnforceAuthorization = true;

        Assert.IsTrue((await service.Jobs.SaveSettingsAsync(Settings(true, 15))).NotAuthorized);
        Assert.IsTrue((await service.Jobs.GetSettingsAsync()).IsValid);
        Assert.IsTrue((await service.Jobs.GetStatesAsync()).IsValid);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task TheStates_AreTheEngines_AndTheScopeJobs_IsOutOfTheGenericCommands(string orm)
    {
        Open(orm);
        var state = new JobStateDto { Kind = "HistoryPurge", LastRun = new JobRunDto { Started = DateTime.UtcNow, Result = EnumJobRunResult.Done, Items = 3 } };
        Assert.IsTrue((await service.Repository.SystemValues.TryReplaceAsync(KntConst.JobsScope, KntConst.JobsStateKeyPrefix + "HistoryPurge", null,
            state.ToJson())).Entity);
        Assert.IsTrue((await service.Jobs.SaveSettingsAsync(Settings(true, 15))).IsValid);

        var states = (await service.Jobs.GetStatesAsync()).Entity;
        Assert.AreEqual(("HistoryPurge", EnumJobRunResult.Done, 3), (states.Single().Kind, states[0].LastRun.Result, states[0].LastRun.Items));

        var stored = (await service.SystemValues.GetAllAsync()).Entity.Where(v => v.Scope == KntConst.JobsScope).ToList();
        Assert.AreEqual(2, stored.Count);
        foreach (var value in stored)
        {
            Assert.IsFalse((await service.SystemValues.SaveAsync(new SystemValueDto
            {
                SystemValueId = value.SystemValueId, Scope = value.Scope, Key = value.Key, Value = "{}"
            })).IsValid, value.Key);
            Assert.IsFalse((await service.SystemValues.DeleteAsync(value.SystemValueId)).IsValid, value.Key);
        }
        Assert.IsFalse((await service.SystemValues.SaveAsync(new SystemValueDto
        {
            SystemValueId = Guid.NewGuid(), Scope = KntConst.JobsScope, Key = "STATE:New", Value = "{}"
        })).IsValid, "a new key of the scope");
    }
}
