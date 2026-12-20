using KNote.Server.Helpers;

namespace KNote.Tests;

/// <summary>
/// The language of a request to the Server (KntLanguage.Of): the one chosen in the web app (its cookie), else the browser's first one
/// (Accept-Language, by its quality), else the server's (in the tests, English).
/// </summary>
[TestClass]
public class KntRequestLanguageTests
{
    [TestMethod]
    [DataRow("de", "es-ES,es;q=0.9", "de")]
    [DataRow(null, "es-ES,es;q=0.9,en;q=0.8", "es")]
    [DataRow(null, "en;q=0.5, fr-CA", "fr")]
    [DataRow(null, "zh-TW", "zh-Hant")]
    [DataRow("xx", "pt-PT", "pt-BR")]
    [DataRow(null, "nl-NL", "en")]
    [DataRow(null, "*", "en")]
    [DataRow(null, "", "en")]
    [DataRow(null, null, "en")]
    public void TheLanguage_IsTheChosenOne_ElseTheBrowsers_ElseTheServers(string? cookie, string? acceptLanguage, string expected)
    {
        Assert.AreEqual(expected, KntLanguage.Of(cookie, acceptLanguage));
    }
}
