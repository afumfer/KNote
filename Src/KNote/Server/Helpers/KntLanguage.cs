using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using KNote.Model.Core;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Net.Http.Headers;

namespace KNote.Server.Helpers;

/// <summary>
/// The language of the interface in the Server (Docs/Dev/Localizacion.md). The server's own, for what it does by itself (the scheduled
/// jobs, the emails): Localization:DefaultLanguage or, without it, the system's (in KNote Local, the user's). And each request's, for its
/// messages: the one chosen in the web app (cookie KNoteLanguage) or, without it, the browser's (Accept-Language). Only the language: the
/// formats (CurrentCulture) stay the server's.
/// </summary>
public static class KntLanguage
{
    public static void KntApplyDefaultLanguage(this WebApplicationBuilder builder) =>
        KntLanguages.Apply(builder.Configuration["Localization:DefaultLanguage"]);

    public static IApplicationBuilder UseKntRequestLanguage(this IApplicationBuilder app)
    {
        var formats = CultureInfo.CurrentCulture;
        var options = new RequestLocalizationOptions
        {
            DefaultRequestCulture = new RequestCulture(formats, CultureInfo.CurrentUICulture),
            SupportedCultures = new[] { formats },
            SupportedUICultures = KntLanguages.All.Select(l => CultureInfo.GetCultureInfo(l.Code)).ToList(),
            RequestCultureProviders = new List<IRequestCultureProvider> { new RequestLanguageProvider() },
            // Content-Language: the language of the texts of the response.
            ApplyCurrentCultureToResponseHeaders = true
        };
        return app.UseRequestLocalization(options);
    }

    /// <summary>The language of a request: KntLanguages.Resolve with the cookie's choice and the browser's first language.</summary>
    public static string Of(string chosen, string acceptLanguage)
    {
        var browser = BrowserCulture(acceptLanguage) ?? CultureInfo.DefaultThreadCurrentUICulture ?? CultureInfo.CurrentUICulture;
        return KntLanguages.Resolve(chosen, browser);
    }

    private static CultureInfo BrowserCulture(string acceptLanguage)
    {
        if (string.IsNullOrWhiteSpace(acceptLanguage) || !StringWithQualityHeaderValue.TryParseList(acceptLanguage.Split(','), out var values))
            return null;

        foreach (var value in values.OrderByDescending(v => v.Quality ?? 1))
        {
            try
            {
                if (value.Value.HasValue && value.Value.Value != "*")
                    return CultureInfo.GetCultureInfo(value.Value.Value);
            }
            catch (CultureNotFoundException)
            {
            }
        }
        return null;
    }

    // The language for both parts: the formats one is not among the supported cultures (only the server's), so they stay the server's.
    private sealed class RequestLanguageProvider : RequestCultureProvider
    {
        public override Task<ProviderCultureResult> DetermineProviderCultureResult(HttpContext httpContext)
        {
            var code = Of(httpContext.Request.Cookies[KntLanguages.CookieName], httpContext.Request.Headers.AcceptLanguage);
            return Task.FromResult(new ProviderCultureResult(code));
        }
    }
}

/// <summary>
/// The language of the request that opened a hub's connection, in each of its calls: they don't go through the middlewares, where the
/// requests get theirs (KntLanguage.UseKntRequestLanguage).
/// </summary>
public sealed class KntHubLanguageFilter : IHubFilter
{
    public ValueTask<object> InvokeMethodAsync(HubInvocationContext invocationContext, Func<HubInvocationContext, ValueTask<object>> next)
    {
        UseLanguageOf(invocationContext.Context);
        return next(invocationContext);
    }

    public Task OnConnectedAsync(HubLifetimeContext context, Func<HubLifetimeContext, Task> next)
    {
        UseLanguageOf(context.Context);
        return next(context);
    }

    public Task OnDisconnectedAsync(HubLifetimeContext context, Exception exception, Func<HubLifetimeContext, Exception, Task> next)
    {
        UseLanguageOf(context.Context);
        return next(context, exception);
    }

    private static void UseLanguageOf(HubCallerContext context)
    {
        var language = context.GetHttpContext()?.Features.Get<IRequestCultureFeature>()?.RequestCulture.UICulture;
        if (language != null)
            CultureInfo.CurrentUICulture = language;
    }
}
