using KNote.ClientWin.Core;
using KNote.Model;

namespace KNote.ClientWin.Tests;

/// <summary>The default values of a new repository (NewRepositoryDefaults): they only look at the disk, and never propose what already exists.</summary>
[TestClass]
public class NewRepositoryDefaultsTests
{
    private string _folder = null!;

    [TestInitialize]
    public void Initialize() => _folder = Directory.CreateTempSubdirectory("knote-new-repository-").FullName;

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_folder, recursive: true);

    [TestMethod]
    public void TheName_IsOneThatNoLinkedRepositoryHas()
    {
        Assert.AreEqual("New repository", Defaults().Name);
        Assert.AreEqual("New repository 2", Defaults(Linked("new REPOSITORY ")).Name);
        Assert.AreEqual("New repository 3", Defaults(Linked("New repository"), Linked("New repository 2")).Name);
    }

    [TestMethod]
    public void TheFileAndTheFolders_AreNamedAfterTheRepository_AndNothingIsCreated()
    {
        var proposal = Defaults().For("My work");

        Assert.AreEqual(Path.Combine(_folder, "Data"), proposal.DataFolder);
        Assert.AreEqual("My_work.db", proposal.DatabaseFile);
        Assert.AreEqual(Path.Combine(_folder, "Resources", "My_work"), proposal.ResourcesFolder);
        Assert.AreEqual("KNote_My_work", proposal.SqlDatabase);
        Assert.AreEqual(0, Directory.GetFileSystemEntries(_folder).Length);
    }

    [TestMethod]
    public void AFolderWithForwardSlashes_IsTheSame()
        => Assert.AreEqual(Defaults().For("Work"), new NewRepositoryDefaults(_folder.Replace('\\', '/'), []).For("Work"));

    [TestMethod]
    [DataRow(null, "Repository.db")]
    [DataRow("  ", "Repository.db")]
    [DataRow("///", "Repository.db")]
    [DataRow("Año 2026 - niños", "Año_2026_-_niños.db")]
    [DataRow(@"..\a=b;c:d", "a_b_c_d.db")]
    public void TheNameOfTheFile_HasNothingThatAPathOrAConnectionStringCantHave(string? name, string expected)
        => Assert.AreEqual(expected, Defaults().For(name).DatabaseFile);

    [TestMethod]
    public void ALongName_IsCut() => Assert.AreEqual(new string('a', 60) + ".db", Defaults().For(new string('a', 300)).DatabaseFile);

    [TestMethod]
    public void AFileThatExists_IsNotProposed()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "Data"));
        File.WriteAllText(Path.Combine(_folder, "Data", "Work.db"), "");

        var proposal = Defaults().For("Work");

        Assert.AreEqual("Work_2.db", proposal.DatabaseFile);
        Assert.AreEqual("Work_2", Path.GetFileName(proposal.ResourcesFolder));
    }

    [TestMethod]
    public void AFileThatExistsInTheDirectoryOfTheUser_IsNotProposed()
    {
        var other = Directory.CreateDirectory(Path.Combine(_folder, "Other")).FullName;
        File.WriteAllText(Path.Combine(other, "Work.db"), "");

        Assert.AreEqual("Work_2.db", Defaults().For("Work", other).DatabaseFile);
        Assert.AreEqual("Work.db", Defaults().For("Work").DatabaseFile);
    }

    [TestMethod]
    public void AFolderWithResources_IsNotProposed_AndAnEmptyOneIs()
    {
        var resources = Directory.CreateDirectory(Path.Combine(_folder, "Resources", "Work")).FullName;
        Assert.AreEqual(resources, Defaults().For("Work").ResourcesFolder);

        File.WriteAllText(Path.Combine(resources, "image.png"), "");
        Assert.AreEqual(resources + "_2", Defaults().For("Work").ResourcesFolder);
    }

    [TestMethod]
    public void TheSqlServer_IsTheOneOfALinkedRepository()
    {
        Assert.AreEqual("", Defaults(Linked("Home")).SqlServer);
        Assert.AreEqual(@"PC\SQL", Defaults(Linked("Home"), LinkedSql("not a connection string"),
            LinkedSql(@"Data Source=PC\SQL; Initial Catalog=KNote; Trusted_Connection=True"), LinkedSql("Data Source=Other")).SqlServer);
        Assert.AreEqual("PC", Defaults(LinkedSql("server=PC;database=KNote")).SqlServer);
    }

    private NewRepositoryDefaults Defaults(params RepositoryRef[] linked) => new(_folder, linked);

    private static RepositoryRef Linked(string name) => new() { Name = name, Provider = "Microsoft.Data.Sqlite", ConnectionString = @"Data Source=C:\a.db" };

    private static RepositoryRef LinkedSql(string connectionString) => new() { Name = "Sql", Provider = "Microsoft.Data.SqlClient", ConnectionString = connectionString };
}
