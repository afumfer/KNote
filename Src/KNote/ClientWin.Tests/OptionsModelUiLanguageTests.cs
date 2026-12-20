using KNote.ClientWin.Core;
using KNote.Model;

namespace KNote.ClientWin.Tests;

/// <summary>Options: the language of the interface goes from the settings to the dialog and back (empty: the system's).</summary>
[TestClass]
public class OptionsModelUiLanguageTests
{
    [TestMethod]
    public void TheLanguage_GoesToTheDialog_AndBack()
    {
        var settings = new AppUserSettings();
        settings.General.UiLanguage = "fr";

        var model = OptionsModel.From(settings, new AppUserState());
        Assert.AreEqual("fr", model.UiLanguage);

        model.UiLanguage = "";
        model.ApplyTo(settings, new AppUserState());
        Assert.AreEqual("", settings.General.UiLanguage);
    }

    [TestMethod]
    public void ASettingsFileWithoutLanguage_IsTheSystems()
    {
        var settings = new AppUserSettings();
        settings.General.UiLanguage = null;

        Assert.AreEqual("", OptionsModel.From(settings, new AppUserState()).UiLanguage);
    }
}
