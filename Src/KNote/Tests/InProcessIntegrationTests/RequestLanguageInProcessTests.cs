using System.Net.Http;
using KNote.Model.Core;
using KNote.Tests.Helpers;

namespace KNote.Tests.InProcessIntegrationTests;

/// <summary>
/// The language of each request to the Server (Docs/Dev/Localizacion.md), said by Content-Language: the one chosen in the web app
/// (cookie KNoteLanguage), else the browser's (Accept-Language), else the server's (in the tests, English).
/// </summary>
[TestClass]
public class RequestLanguageInProcessTests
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
    [DataRow("es", "fr-FR", "es")]
    [DataRow(null, "fr-FR,fr;q=0.9", "fr")]
    [DataRow(null, null, "en")]
    public async Task ARequest_IsInTheLanguageChosen_ElseTheBrowsers_ElseTheServers(string? cookie, string? acceptLanguage, string expected)
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/systemvalues/repositoryname");
        if (cookie != null)
            request.Headers.Add("Cookie", $"{KntLanguages.CookieName}={cookie}");
        if (acceptLanguage != null)
            request.Headers.Add("Accept-Language", acceptLanguage);

        var httpRes = await client.SendAsync(request);

        Assert.IsTrue(httpRes.IsSuccessStatusCode);
        Assert.AreEqual(expected, string.Join(",", httpRes.Content.Headers.ContentLanguage));
    }
}
