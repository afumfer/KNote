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

    // The few texts of index.html, shown before the app (and its resources) is loaded: in the language chosen or the browser's.
    var bootTexts = {
        "cs": ["Načítání...", "Došlo k neošetřené chybě.", "Znovu načíst"],
        "de": ["Wird geladen...", "Ein unerwarteter Fehler ist aufgetreten.", "Neu laden"],
        "es": ["Cargando...", "Se ha producido un error no controlado.", "Volver a cargar"],
        "fr": ["Chargement...", "Une erreur inattendue s'est produite.", "Recharger"],
        "it": ["Caricamento...", "Si è verificato un errore non gestito.", "Ricarica"],
        "ja": ["読み込み中...", "予期しないエラーが発生しました。", "再読み込み"],
        "ko": ["로드 중...", "처리되지 않은 오류가 발생했습니다.", "다시 로드"],
        "pl": ["Ładowanie...", "Wystąpił nieobsługiwany błąd.", "Załaduj ponownie"],
        "pt-BR": ["Carregando...", "Ocorreu um erro não tratado.", "Recarregar"],
        "ru": ["Загрузка...", "Произошла необработанная ошибка.", "Перезагрузить"],
        "tr": ["Yükleniyor...", "İşlenmeyen bir hata oluştu.", "Yeniden yükle"],
        "zh-Hans": ["正在加载...", "发生了未处理的错误。", "重新加载"],
        "zh-Hant": ["正在載入...", "發生未處理的錯誤。", "重新載入"]
    };

    // As KntLanguages.Resolve: the code, its parent, the Chinese scripts by region, another one of the same language.
    function resolve(code) {
        if (!code) return null;
        if (bootTexts[code]) return code;
        var lower = code.toLowerCase();
        if (lower.indexOf("zh") === 0)
            return /-(tw|hk|mo|hant)/.test(lower) ? "zh-Hant" : "zh-Hans";
        var base = lower.split("-")[0];
        if (bootTexts[base]) return base;
        for (var key in bootTexts)
            if (key.toLowerCase().split("-")[0] === base) return key;
        return null;
    }

    document.addEventListener("DOMContentLoaded", function () {
        var chosen = window.kntLanguage.get();
        var candidates = chosen ? [chosen] : (navigator.languages || [navigator.language]);
        var texts = null;
        for (var i = 0; i < candidates.length && !texts; i++) {
            var code = resolve(candidates[i]);
            if (code) texts = bootTexts[code];
            else if (candidates[i] && candidates[i].toLowerCase().split("-")[0] === "en") break;
        }
        if (!texts) return;
        var names = ["loading", "error", "reload"];
        names.forEach(function (name, index) {
            document.querySelectorAll('[data-knt-text="' + name + '"]').forEach(function (element) {
                element.textContent = texts[index];
            });
        });
    });
})();
