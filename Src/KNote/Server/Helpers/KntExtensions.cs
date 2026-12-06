using KNote.Model;
using KNote.Repository;
using KNote.Ai;
using KNote.Server.Ai;
using KNote.Service.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace KNote.Server.Helpers;

public static class KntExtensions
{
    private static KntService _kntServiceForMessageBroker;

    // The service of each request is the one of the session's repository (the knt_repo claim of its token), or of the
    // default repository without a user. The controllers set its UserIdentityName.
    public static IServiceCollection KntAddServices(this IServiceCollection services, KntRepositories repositories)
    {
        if (services == null)
        {
            throw new ArgumentNullException(nameof(services));
        }

        services.AddSingleton(repositories);
        services.AddScoped<IKntService>(provider =>
        {
            var httpContext = provider.GetRequiredService<IHttpContextAccessor>().HttpContext;
            var service = repositories.CreateService(repositories.ForUser(httpContext?.User), null, httpContext?.Request);
            service.EmbeddingGenerators = provider.GetService<IKntEmbeddingGenerators>();
            service.DocumentReader = provider.GetService<IKntDocumentReader>();
            // The search asks the engine for the update of the semantic index (J6, T14).
            service.IndexRefresher = provider.GetService<IKntIndexRefresher>();
            // The installation it runs in (T51).
            service.JobHost = provider.GetService<KNote.Service.Jobs.IKntJobHost>();
            return service;
        });

        return services;
    }

    // The Web AI assistant (AiAssistantController): the providers of the "ai" configuration section, bound when
    // first used (so the in-process tests can still override them), and how their chat clients are built. Its
    // embeddings providers are the Server's embedding models (KNote Atlas), given to the service of each request.
    public static IServiceCollection KntAddAiAssistant(this IServiceCollection services, IConfiguration configuration)
    {
        if (services == null)
        {
            throw new ArgumentNullException(nameof(services));
        }

        services.Configure<AiConfig>(configuration.GetSection("ai"));
        services.AddSingleton<AiProvidersCatalog>();
        services.AddSingleton<IAiChatClientProvider, AiChatClientProvider>();
        services.AddSingleton<IKntEmbeddingGenerators>(provider =>
        {
            var catalog = provider.GetRequiredService<AiProvidersCatalog>();
            return new AiEmbeddingGenerators(() => catalog.EmbeddingProviders);
        });
        // The reader of the documents (KNote Atlas, stage 4): no AI nor configuration, one for the Server.
        services.AddSingleton<IKntDocumentReader, AiDocumentReader>();

        return services;
    }

    // "Forgot your password?": the links sent by email (the "PasswordReset" section) through the Server's SMTP account
    // (the "Email" section), bound when first used like the "ai" section.
    public static IServiceCollection KntAddPasswordReset(this IServiceCollection services, IConfiguration configuration)
    {
        if (services == null)
        {
            throw new ArgumentNullException(nameof(services));
        }

        services.Configure<PasswordResetConfig>(configuration.GetSection("PasswordReset"));
        services.Configure<EmailConfig>(configuration.GetSection("Email"));
        services.AddSingleton<IEmailSender, SmtpEmailSender>();
        services.AddSingleton<KntPasswordResetMail>();

        return services;
    }

    // KNote Local (AppSettings:ServeRepositoryResources): the resources of each repository from its folder at
    // /KNote/Resources/{RepositoryId}/... (its ResourcesContainerRootUrl, see KntRepositories). The repository is looked up
    // in each request, so one linked or unlinked since the server started is served (or not) at once. Anonymous, as the
    // resources served by IIS or by MountResourceContainerOnStartup; nothing outside the repository's folder.
    public static WebApplication MapKntRepositoryResources(this WebApplication app, AppSettings appSettings)
    {
        if (!appSettings.ServeRepositoryResources)
            return app;

        var contentTypes = new FileExtensionContentTypeProvider();
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        app.MapGet(KntRepositories.ResourcesPath + "/{repositoryId:guid}/{**path}", (Guid repositoryId, string path, KntRepositories repositories) =>
        {
            var root = repositories.Find(repositoryId)?.RepositoryRef.ResourcesContainerRootPath;
            if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(path))
                return Results.NotFound();

            var rootFolder = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var file = Path.GetFullPath(Path.Combine(rootFolder, path));
            if (!file.StartsWith(rootFolder, comparison) || !File.Exists(file))
                return Results.NotFound();

            if (!contentTypes.TryGetContentType(file, out var contentType))
                contentType = "application/octet-stream";
            return Results.File(file, contentType, enableRangeProcessing: true);
        });
        return app;
    }

    // The files of the Client (UseStaticFiles and the index.html fallback): index.html and its css/js keep their URLs from one
    // version to the next, so browsers must revalidate them (ETag, 304 when unchanged) or they keep using the old ones until a
    // hard refresh. The same for _framework: since .NET 10, _framework/dotnet.js (always that URL) carries the boot config, with
    // the fingerprinted names and hashes of the assemblies; a cached one from a former build asks for assemblies that are no
    // longer there and the app does not start. The loader already fetches the assemblies with "no-cache".
    public static StaticFileOptions KntClientStaticFileOptions() => new()
    {
        OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache"
    };

    // With MountResourceContainerOnStartup, the resources folder of each repository is served from its url (a path of
    // this host, e.g. /KNoteResources). Without it, they are served by the web server (IIS virtual directory) or, when
    // they are in this host's web root, by UseStaticFiles.
    public static IApplicationBuilder KntAddResourcesStaticFiles(this IApplicationBuilder app, AppSettings appSettings, KntRepositories repositories)
    {
        if (app == null)
        {
            throw new ArgumentNullException(nameof(app));
        }
        if (appSettings == null)
        {
            throw new ArgumentNullException(nameof(appSettings));
        }
        if (repositories == null)
        {
            throw new ArgumentNullException(nameof(repositories));
        }

        if (!appSettings.MountResourceContainerOnStartup)
            return app;

        foreach (var repositoryRef in repositories.All.Select(r => r.RepositoryRef))
        {
            if (string.IsNullOrEmpty(repositoryRef.ResourcesContainerRootPath) || repositoryRef.ResourcesContainerRootUrl?.StartsWith('/') != true)
                continue;

            var options = new StaticFileOptions
            {
                FileProvider = new PhysicalFileProvider(repositoryRef.ResourcesContainerRootPath),
                RequestPath = repositoryRef.ResourcesContainerRootUrl.TrimEnd('/')
            };
            app.UseMiddleware<StaticFileMiddleware>(Options.Create(options));
        }

        return app;
    }
    
    public static async Task KntConfigureMessageBroker(this IApplicationBuilder app, AppSettings appSettings, RepositoryRef repositoryRef)
    {
        if (appSettings == null)
        {
            throw new ArgumentNullException(nameof(appSettings));
        }
        if (repositoryRef == null)
        {
            throw new ArgumentNullException(nameof(repositoryRef));
        }

        // Experimental ------------------------------------------------------------------------
        //
        // To use the message broker force an instance of the service layer at the application
        // level with the use of the enable activeMessageBroker parameter in its constructor.
        // (No use: "var kntServiceForMessageBroker = app.Services.GetRequiredService<KntService>();")
        //

        if (appSettings.ActivateMessageBroker)
        {
            _kntServiceForMessageBroker = new KntService(KntRepositoryFactory.Create(repositoryRef), true);
            await _kntServiceForMessageBroker.InitMessageBrokerAsync();
        }
        // -------------------------------------------------------------------------------------
    }

    public static IKntService GetMessageBroker(this IApplicationBuilder app)
    {
        return _kntServiceForMessageBroker;
    }
}
