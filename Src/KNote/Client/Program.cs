using KNote.Client;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using KNote.Client.AppStoreService;
using KNote.Client.Auth;
using Radzen;
using Microsoft.JSInterop;
using KNote.Model.Core;


var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("app");
builder.RootComponents.Add<HeadOutlet>("head::after");
        
builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });

builder.Services.AddOptions();

builder.Services.AddScoped<IStore, Store>();
builder.Services.AddScoped<KntWindows>();
builder.Services.AddScoped<AlarmNotices>();

builder.Services.AddAuthorizationCore();            
builder.Services.AddScoped<AuthenticationProviderJWT>();
builder.Services.AddScoped<AuthenticationStateProvider, AuthenticationProviderJWT>(
    provider => provider.GetRequiredService<AuthenticationProviderJWT>()
);
builder.Services.AddScoped<ILoginService, AuthenticationProviderJWT>(
    provider => provider.GetRequiredService<AuthenticationProviderJWT>()
);
builder.Services.AddScoped<KntSignIn>();
builder.Services.AddScoped<KntAccess>();

builder.Services.AddRadzenComponents();
// Radzen's own texts in the languages Radzen doesn't bring (Docs/Dev/Localizacion.md); after AddRadzenComponents, so this one is used.
builder.Services.AddSingleton<Radzen.ILocalizer, KNote.Client.Helpers.RadzenTextsLocalizer>();

var host = builder.Build();

// The language of the interface (Docs/Dev/Localizacion.md): the one chosen in this browser, else the browser's. Before the app starts:
// changing it starts the app again (js/knt-language.js).
var js = host.Services.GetRequiredService<IJSRuntime>();
var language = KntLanguages.Apply(await js.InvokeAsync<string?>("kntLanguage.get"));
await js.InvokeVoidAsync("kntLanguage.setDocumentLanguage", language);

await host.RunAsync();
