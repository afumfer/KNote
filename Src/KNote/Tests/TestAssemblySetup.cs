using System.Globalization;

namespace KNote.Tests;

/// <summary>
/// Before any test: the interface's language is English, whatever the machine's (Docs/Dev/Localizacion.md). The tests compare KNote's
/// messages with their English texts; on a machine in Spanish they would come in Spanish. Only the language: the formats (dates,
/// numbers) stay the machine's, as the tests have always run with them.
/// </summary>
[TestClass]
public class TestAssemblySetup
{
    [AssemblyInitialize]
    public static void Initialize(TestContext context)
    {
        var english = CultureInfo.GetCultureInfo("en");
        CultureInfo.DefaultThreadCurrentUICulture = english;
        CultureInfo.CurrentUICulture = english;
    }

    [TestMethod]
    public void TheInterfaceLanguage_IsEnglish()
    {
        Assert.AreEqual("en", CultureInfo.CurrentUICulture.Name);
        Assert.AreEqual("System language", KNote.Model.Resources.KntTexts.Language_System);
    }
}
