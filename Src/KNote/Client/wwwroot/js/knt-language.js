// The language of the interface chosen in this browser (Docs/Dev/Localizacion.md): a cookie (KntLanguages.CookieName), so that the
// Server knows it in each request too. Read by Program.cs before the app starts, written by the Appearance panel (KntThemeSelector),
// which then reloads the app: the language is applied when it starts.
(function () {
    var cookie = "KNoteLanguage";
    var maxAge = 365 * 24 * 60 * 60;

    function getCookie(name) {
        var match = document.cookie.match(new RegExp("(?:^|; )" + name + "=([^;]*)"));
        return match ? decodeURIComponent(match[1]) : null;
    }

    window.kntLanguage = {
        // The code chosen, or null for the browser's language.
        get: function () {
            var code = getCookie(cookie);
            return code && /^[A-Za-z]{2,3}(-[A-Za-z0-9]+)*$/.test(code) ? code : null;
        },
        // Chooses a language (an empty code: the browser's) and starts the app again with it.
        set: function (code) {
            if (code)
                document.cookie = cookie + "=" + encodeURIComponent(code) + "; max-age=" + maxAge + "; path=/; SameSite=Lax";
            else
                document.cookie = cookie + "=; max-age=0; path=/; SameSite=Lax";
            location.reload();
        },
        // The language the app shows, in <html lang> (screen readers, the browser's spelling and translation).
        setDocumentLanguage: function (code) {
            document.documentElement.lang = code;
        }
    };
})();
