using System.Net.Http;
using System.Net.Http.Json;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Tests.Helpers;

namespace KNote.Tests.InProcessIntegrationTests;

/// <summary>
/// The repository's name for the header of the Web (api/systemvalues/repositoryname): read without signing
/// in, since Home is public. The rest of SystemValuesController stays for Admins only.
/// </summary>
[TestClass]
public class SystemValuesInProcessTests
{
    private static KNoteWebApplicationFactory _factory = null!;
    private static HttpClient _httpClient = null!;

    [ClassInitialize]
    public static async Task ClassInitialize(TestContext context)
    {
        (_factory, _httpClient) = await InProcessTestHost.CreateAuthenticatedClientAsync();
    }

    [ClassCleanup]
    public static async Task ClassCleanup()
    {
        _httpClient.Dispose();
        await _factory.DisposeAsync();
    }

    [TestMethod]
    public async Task RepositoryName_WithoutSigningIn_IsTheNameGivenToTheDatabase()
    {
        using var anonymous = _factory.CreateClient();

        var httpRes = await anonymous.GetAsync("api/systemvalues/repositoryname");
        var res = await httpRes.Content.ReadFromJsonAsync<Result<string>>();

        Assert.IsTrue(httpRes.IsSuccessStatusCode);
        // The RepositoryRef:Name KNoteWebApplicationFactory configures, given to its new database.
        Assert.AreEqual("KNoteInProcessTests", res?.Entity);
    }

    // The mark of the note citations (api/systemvalues/citationmark): read without signing in, as the name (Home shows notes);
    // changed only by an Admin.
    [TestMethod]
    public async Task CitationMark_IsReadWithoutSigningIn_AndChangedByAnAdmin()
    {
        using var anonymous = _factory.CreateClient();

        async Task<string?> ReadAsync() =>
            (await (await anonymous.GetAsync("api/systemvalues/citationmark")).Content.ReadFromJsonAsync<Result<string>>())?.Entity;

        Assert.AreEqual("#", await ReadAsync());
        Assert.AreEqual(System.Net.HttpStatusCode.Unauthorized, (await anonymous.PutAsJsonAsync("api/systemvalues/citationmark", "KN#")).StatusCode);

        var invalid = await _httpClient.PutAsJsonAsync("api/systemvalues/citationmark", "KNOTE#");
        Assert.AreEqual(System.Net.HttpStatusCode.BadRequest, invalid.StatusCode);
        StringAssert.Contains((await invalid.Content.ReadFromJsonAsync<Result<RepositoryInfoDto>>())?.ErrorMessage, "e.g. KN#");

        try
        {
            var saved = await _httpClient.PutAsJsonAsync("api/systemvalues/citationmark", "kn#");
            Assert.IsTrue(saved.IsSuccessStatusCode);
            Assert.AreEqual("KN#", (await saved.Content.ReadFromJsonAsync<Result<RepositoryInfoDto>>())?.Entity?.CitationMark);
            Assert.AreEqual("KN#", await ReadAsync());
        }
        finally
        {
            (await _httpClient.PutAsJsonAsync("api/systemvalues/citationmark", "#")).EnsureSuccessStatusCode();
        }
    }

    [TestMethod]
    public async Task AppSettings_WithoutSigningIn_IsUnauthorized()
    {
        using var anonymous = _factory.CreateClient();

        var httpRes = await anonymous.GetAsync("api/systemvalues/getappsettings");

        Assert.AreEqual(System.Net.HttpStatusCode.Unauthorized, httpRes.StatusCode);
    }
}
