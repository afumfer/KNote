using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Tests.Helpers;

namespace KNote.Tests.InProcessIntegrationTests;

/// <summary>api/savedfilters: the saved filters of the user of the session, and the roles that can save them.</summary>
[TestClass]
public class SavedFiltersInProcessTests
{
    private const string Password = "Filters-InProcess-1!";

    private static KNoteWebApplicationFactory _factory = null!;

    [ClassInitialize]
    public static async Task ClassInitialize(TestContext context)
    {
        _factory = new KNoteWebApplicationFactory();
        _factory.AppConfiguration["RateLimits:SignInPerMinute"] = "1000";
        using var client = _factory.CreateClient();
        await client.GetAsync("api/systemvalues/repositoryname");
    }

    [ClassCleanup]
    public static async Task ClassCleanup() => await _factory.DisposeAsync();

    [TestMethod]
    public async Task SaveChangeRenameAndDelete_OnlyForItsUser()
    {
        using var client = await NewClientAsync(nameof(EnumRoles.Staff));
        using var other = await NewClientAsync(nameof(EnumRoles.Staff));
        var criteria = new NotesFilterDto { Topic = "Compañía", SearchInResources = true, ModifiedTo = new DateTime(2026, 5, 6), MeaningText = "plans" };

        var created = await ReadAsync<SavedNotesFilterDto>(await client.PostAsJsonAsync("api/savedfilters", new SavedNotesFilterDto { Name = "Mine", Filter = criteria }));
        var read = (await ReadAsync<List<SavedNotesFilterDto>>(await client.GetAsync("api/savedfilters"))).Single();

        Assert.AreEqual(created.NoteId, read.NoteId);
        Assert.IsFalse(SavedNotesFilterRules.IsChanged(read, criteria), "The same after the trip.");
        Assert.IsEmpty(await ReadAsync<List<SavedNotesFilterDto>>(await other.GetAsync("api/savedfilters")));

        criteria.Topic = "other";
        await ReadAsync<SavedNotesFilterDto>(await client.PostAsJsonAsync("api/savedfilters", new SavedNotesFilterDto { NoteId = read.NoteId, Name = "Mine", Filter = criteria }));
        await ReadAsync<SavedNotesFilterDto>(await client.PostAsJsonAsync("api/savedfilters", new SavedNotesFilterDto { NoteId = read.NoteId, Name = "Renamed" }));
        read = (await ReadAsync<List<SavedNotesFilterDto>>(await client.GetAsync("api/savedfilters"))).Single();
        Assert.AreEqual("Renamed", read.Name);
        Assert.AreEqual("other", read.Filter.Topic);

        Assert.AreEqual(HttpStatusCode.OK, (await client.DeleteAsync($"api/savedfilters/{read.NoteId}")).StatusCode);
        Assert.IsEmpty(await ReadAsync<List<SavedNotesFilterDto>>(await client.GetAsync("api/savedfilters")));
    }

    [TestMethod]
    public async Task ARepeatedName_IsABadRequestWithItsReason()
    {
        using var client = await NewClientAsync(nameof(EnumRoles.Staff));
        var filter = new SavedNotesFilterDto { Name = "Mine", Filter = new NotesFilterDto() };
        await ReadAsync<SavedNotesFilterDto>(await client.PostAsJsonAsync("api/savedfilters", filter));

        var res = await client.PostAsJsonAsync("api/savedfilters", filter);

        Assert.AreEqual(HttpStatusCode.BadRequest, res.StatusCode);
        StringAssert.Contains((await res.Content.ReadFromJsonAsync<Result<SavedNotesFilterDto>>())!.ErrorMessage, SavedNotesFilterRules.NameInUse("Mine"));
    }

    [TestMethod]
    public async Task AGuest_ReadsButDoesNotSave_AndWithoutSession_Nothing()
    {
        using var guest = await NewClientAsync(nameof(EnumRoles.Guest));
        using var anonymous = _factory.CreateClient();

        Assert.IsEmpty(await ReadAsync<List<SavedNotesFilterDto>>(await guest.GetAsync("api/savedfilters")));
        Assert.AreEqual(HttpStatusCode.Forbidden,
            (await guest.PostAsJsonAsync("api/savedfilters", new SavedNotesFilterDto { Name = "Mine", Filter = new NotesFilterDto() })).StatusCode);
        Assert.AreEqual(HttpStatusCode.Forbidden, (await guest.DeleteAsync($"api/savedfilters/{Guid.NewGuid()}")).StatusCode);
        Assert.AreEqual(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("api/savedfilters")).StatusCode);
    }

    private static async Task<HttpClient> NewClientAsync(string role)
    {
        var id = Guid.NewGuid();
        var userName = $"flt-{id:N}"[..24];
        using (var service = _factory.CreateServiceForRepository(0))
        {
            var res = await service.Users.CreateAsync(new UserRegisterDto
            {
                UserName = userName, EMail = $"{id:N}@knote.tests", FullName = userName, RoleDefinition = role, Password = Password
            });
            Assert.IsTrue(res.IsValid, res.ErrorMessage);
        }

        var client = _factory.CreateClient();
        var token = await (await client.PostAsJsonAsync("api/users/login", new UserCredentialsDto { UserName = userName, Password = Password }))
            .Content.ReadFromJsonAsync<UserTokenDto>();
        Assert.IsTrue(token!.success, token.error);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("bearer", token.token);
        return client;
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage httpRes)
    {
        var body = await httpRes.Content.ReadAsStringAsync();
        Assert.IsTrue(httpRes.IsSuccessStatusCode, $"{httpRes.StatusCode}: {body}");
        var res = System.Text.Json.JsonSerializer.Deserialize<Result<T>>(body, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        Assert.IsTrue(res!.IsValid, res.ErrorMessage);
        return res.Entity!;
    }
}
