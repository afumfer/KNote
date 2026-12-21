using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace KNote.Model.Core;

/// <summary>
/// The languages of KNote's interface (Docs/Dev/Localizacion.md): English, the neutral one (the texts of every Resources\XxxTexts.resx),
/// and the ones .NET brings its own texts in. Directory.Build.props (SatelliteResourceLanguages) has the same list. Each with its name
/// in that language, as the language selectors show it whatever the language of the interface.
/// </summary>
public static class KntLanguages
{
    public const string Neutral = "en";

    // The web app's choice, in the browser: the code of the language, or none for the browser's. A cookie, so that the Server knows it
    // in each request (also in the connections of the hubs).
    public const string CookieName = "KNoteLanguage";

    public sealed record Language(string Code, string NativeName);

    public static IReadOnlyList<Language> All { get; } = new Language[]
    {
        new("en", "English"),
        new("cs", "Čeština"),
        new("de", "Deutsch"),
        new("es", "Español"),
        new("fr", "Français"),
        new("it", "Italiano"),
        new("ja", "日本語"),
        new("ko", "한국어"),
        new("pl", "Polski"),
        new("pt-BR", "Português (Brasil)"),
        new("ru", "Русский"),
        new("tr", "Türkçe"),
        new("zh-Hans", "中文(简体)"),
        new("zh-Hant", "中文(繁體)")
    };

    public static Language Find(string code) =>
        string.IsNullOrWhiteSpace(code) ? null : All.FirstOrDefault(l => string.Equals(l.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));

    public static bool IsSupported(string code) => Find(code) != null;

    /// <summary>The language of the system (in the web app, of the browser), as the process started: before Apply changed it.</summary>
    public static CultureInfo SystemUICulture { get; } = CultureInfo.CurrentUICulture;

    /// <summary>The language the system's option gives (Resolve with none chosen).</summary>
    public static Language SystemLanguage => Find(Resolve(null, SystemUICulture));

    /// <summary>
    /// Sets the language of the interface for the whole process (also the threads of the pool, where the jobs run): the one chosen or,
    /// without it, the system's (Resolve). Once, when an app starts, before it shows anything. The formats (CurrentCulture) stay the
    /// system's. Gives the code applied.
    /// </summary>
    public static string Apply(string chosen)
    {
        var code = Resolve(chosen, SystemUICulture);
        var culture = CultureInfo.GetCultureInfo(code);
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentUICulture = culture;
        return code;
    }

    /// <summary>
    /// The language the interface is shown in. The one chosen by the user, if KNote has it. If not (none chosen, or one KNote no
    /// longer has), the one of the system (in the web app, of the browser): its culture or one of its parents (es-MX → es,
    /// zh-CN → zh-Hans, zh-HK → zh-Hant); else another one of the same language (pt-PT → pt-BR); else English.
    /// </summary>
    public static string Resolve(string chosen, CultureInfo system)
    {
        var language = Find(chosen);
        if (language != null)
            return language.Code;

        for (var culture = system; culture != null && !string.IsNullOrEmpty(culture.Name); culture = culture.Parent)
        {
            language = Find(culture.Name);
            if (language != null)
                return language.Code;
        }

        if (system != null && !string.IsNullOrEmpty(system.Name))
        {
            // By the first part of the code (pt-BR → pt): the language, without a CultureInfo for each one.
            var languageName = system.TwoLetterISOLanguageName;
            language = All.FirstOrDefault(l => string.Equals(l.Code.Split('-')[0], languageName, StringComparison.OrdinalIgnoreCase));
            if (language != null)
                return language.Code;
        }

        return Neutral;
    }
}
