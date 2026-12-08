using KNote.Model;
using KNote.Model.Jobs;

namespace KNote.Tests;

/// <summary>
/// Who maintains a job of the repository, in the notices of the searches (KNote Atlas, stage 3a, A8: JobTexts.Maintainer), and why the
/// maintenance of the index does not run in an installation (A5).
/// </summary>
[TestClass]
public class JobTextsMaintainerTests
{
    private static JobLeaseDto Lease(string installationId, EnumJobHosts host, string? userName = null) =>
        new() { InstallationId = installationId, Computer = "PC-1", Host = host, UserName = userName, Until = DateTime.UtcNow };

    [TestMethod]
    public void Maintainer_ThisInstallation_TheServer_OrAnotherComputer()
    {
        Assert.AreEqual("this Server", JobTexts.Maintainer(Lease("server-1", EnumJobHosts.Server), "SERVER-1"));
        Assert.AreEqual("this computer", JobTexts.Maintainer(Lease("desktop-1", EnumJobHosts.Desktop, "ana"), "desktop-1"));
        Assert.AreEqual("the Server", JobTexts.Maintainer(Lease("server-1", EnumJobHosts.Server), "desktop-1"));
        Assert.AreEqual("another computer: PC-1, ana", JobTexts.Maintainer(Lease("desktop-2", EnumJobHosts.Desktop, "ana"), "desktop-1"));
        Assert.AreEqual("another computer: PC-1", JobTexts.Maintainer(Lease("desktop-2", EnumJobHosts.Desktop), null));
        Assert.AreEqual("", JobTexts.Maintainer(null!, "desktop-1"));
    }

    [TestMethod]
    public void ModelNotHere_SaysTheModel_OrThatTheRepositoryHasNone()
    {
        Assert.AreEqual("The model bge-m3 is not configured on this computer", JobTexts.ModelNotHere("bge-m3"));
        StringAssert.Contains(JobTexts.ModelNotHere(null), "has no embedding model");
        Assert.AreEqual("Semantic index maintenance", JobTexts.KindName(JobKinds.IndexMaintenance));
    }
}
