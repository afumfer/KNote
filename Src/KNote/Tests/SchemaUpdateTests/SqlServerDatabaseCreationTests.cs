using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using Microsoft.Data.SqlClient;

namespace KNote.Tests.SchemaUpdateTests;

/// <summary>
/// The database of a new repository in SQL Server: created when it is asked for (ServiceRef, createDatabase) and never by opening one that
/// doesn't exist. It needs a SQL Server: KNOTE_TEST_SQLSERVER with its name (e.g. .\SQLEXPRESS) and the Windows account allowed to create
/// databases; without it, the tests are skipped. Each one uses a database of its own, deleted at the end.
/// </summary>
[TestClass]
public class SqlServerDatabaseCreationTests
{
    private static readonly string? Server = Environment.GetEnvironmentVariable("KNOTE_TEST_SQLSERVER");
    private readonly string _database = $"KNote_Test_{Guid.NewGuid():N}";

    [TestInitialize]
    public void Initialize()
    {
        if (string.IsNullOrWhiteSpace(Server))
            Assert.Inconclusive("KNOTE_TEST_SQLSERVER is not set.");
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (!string.IsNullOrWhiteSpace(Server) && Exists())
            Scalar($"ALTER DATABASE [{_database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_database}]");
    }

    [TestMethod]
    public async Task ANewRepository_IsCreated_AndWorksWithBothOrms()
    {
        var created = new ServiceRef(NewRepositoryRef("EntityFramework"), "jdoe", createDatabase: true);
        Assert.IsTrue(await created.Service.CreateDataBase());
        Assert.AreEqual("Año de Eva", created.Name);

        foreach (var orm in new[] { "EntityFramework", "Dapper" })
        {
            var opened = new ServiceRef(NewRepositoryRef(orm), "jdoe", enforceAuthorization: false);
            Assert.AreEqual(created.RepositoryId, opened.RepositoryId);

            var home = (await opened.Service.Folders.GetHomeAsync()).Entity;
            var folder = await opened.Service.Folders.SaveAsync(new FolderDto { Name = $"Folder {orm}", ParentId = home.FolderId });
            Assert.IsTrue(folder.IsValid, folder.ErrorMessage);
        }

        // Creating it again opens it, as with a Sqlite file.
        Assert.AreEqual(created.RepositoryId, new ServiceRef(NewRepositoryRef("EntityFramework"), "jdoe", createDatabase: true).RepositoryId);
    }

    [TestMethod]
    public void OpeningADatabaseThatDoesNotExist_SaysIt_AndDoesNotCreateIt()
    {
        var error = Assert.ThrowsExactly<InvalidOperationException>(() => new ServiceRef(NewRepositoryRef("EntityFramework"), "jdoe"));

        StringAssert.Contains(error.Message, _database, "the error of SQL Server, not the one of EF about transient failures");
        Assert.IsFalse(Exists());
    }

    private RepositoryRef NewRepositoryRef(string orm) => new()
    {
        Name = "Año de Eva",
        Orm = orm,
        Provider = "Microsoft.Data.SqlClient",
        // As the repository editor of the desktop app writes it.
        ConnectionString = $"Data Source={Server}; Initial Catalog={_database}; Trusted_Connection=True; Connection Timeout=60; MultipleActiveResultSets=true;Encrypt=false"
    };

    private bool Exists() => Scalar($"SELECT DB_ID('{_database}')") is int or short;

    private static object? Scalar(string sql)
    {
        using var connection = new SqlConnection($"Data Source={Server}; Initial Catalog=master; Trusted_Connection=True; Encrypt=false");
        connection.Open();
        using var command = new SqlCommand(sql, connection);
        return command.ExecuteScalar();
    }
}
