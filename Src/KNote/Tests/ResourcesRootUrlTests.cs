using KNote.Model;

namespace KNote.Tests;

[TestClass]
public class ResourcesRootUrlTests
{
    [TestMethod]
    [DataRow(@"C:\Users\me\AppData\Local\KNote\ResourcesCache", "file:///C:/Users/me/AppData/Local/KNote/ResourcesCache")]
    [DataRow(@"D:\Resources\", "file:///D:/Resources", DisplayName = "Without the separator at the end")]
    [DataRow(@"D:\", "file:///D:")]
    [DataRow(@"\\server\share\KNote", "file://server/share/KNote", DisplayName = "A network folder")]
    [DataRow(@"C:\Mis notas\José #1", "file:///C:/Mis%20notas/José%20%231", DisplayName = "The symbols escaped, not the accents")]
    [DataRow(@"C:\a%20b\R&D (x)", "file:///C:/a%2520b/R%26D%20%28x%29")]
    [DataRow("Resources", "", DisplayName = "Not a full path")]
    [DataRow("C", "")]
    [DataRow("", "")]
    [DataRow(null, "")]
    public void FromFolder(string folder, string url) => Assert.AreEqual(url, ResourcesRootUrl.FromFolder(folder));

    [TestMethod]
    public void OrFromFolder_KeepsTheUrlGiven_AndCalculatesAnEmptyOne()
    {
        Assert.AreEqual("http://intranet/KNote", ResourcesRootUrl.OrFromFolder(" http://intranet/KNote ", @"D:\Resources"));
        Assert.AreEqual("file:///D:/Resources", ResourcesRootUrl.OrFromFolder("  ", @"D:\Resources"));
        Assert.AreEqual("", ResourcesRootUrl.OrFromFolder(null, ""));
    }

    [TestMethod]
    [DataRow("", @"D:\Old", "file:///D:/New", DisplayName = "Empty")]
    [DataRow("file:///D:/Old", @"D:\Old", "file:///D:/New", DisplayName = "The one of the old folder")]
    [DataRow("file:///D:/My old", @"D:\My old\", "file:///D:/New", DisplayName = "As KNote wrote it before")]
    [DataRow("http://intranet/KNote", @"D:\Old", "http://intranet/KNote", DisplayName = "The user's")]
    [DataRow("file:///E:/Other", @"D:\Old", "file:///E:/Other", DisplayName = "The user's, of another folder")]
    public void Follow(string url, string oldFolder, string expected) =>
        Assert.AreEqual(expected, ResourcesRootUrl.Follow(url, oldFolder, @"D:\New"));
}
