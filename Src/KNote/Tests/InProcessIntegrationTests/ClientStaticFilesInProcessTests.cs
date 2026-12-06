using KNote.Server.Helpers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace KNote.Tests.InProcessIntegrationTests;

/// <summary>
/// The files of the Web app are revalidated by the browser (Cache-Control: no-cache), also those of _framework: since .NET 10,
/// _framework/dotnet.js (always that URL) carries the boot config with the fingerprinted names and hashes of the assemblies,
/// and a cached one from a former build or version asks for assemblies that are no longer there (the app does not start).
/// The options are tested on their own: the test host does not serve the files of the Client (they are static web assets
/// of a build, served in Development and Local).
/// </summary>
[TestClass]
public class ClientStaticFilesInProcessTests
{
    [TestMethod]
    [DataRow("/_framework/dotnet.js")]
    [DataRow("/_framework/blazor.webassembly.js")]
    [DataRow("/index.html")]
    [DataRow("/css/knt-theme.css")]
    public void TheFilesOfTheWebApp_AreRevalidated(string path)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = path;

        KntExtensions.KntClientStaticFileOptions().OnPrepareResponse(new StaticFileResponseContext(httpContext, new NotFoundFileInfo(path)));

        Assert.AreEqual("no-cache", httpContext.Response.Headers.CacheControl.ToString(), path);
    }
}
