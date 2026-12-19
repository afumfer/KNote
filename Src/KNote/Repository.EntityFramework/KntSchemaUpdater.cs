using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using KNote.Model;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace KNote.Repository.EntityFramework;

/// <summary>
/// Brings an existing database up to date with schema changes that are additive-only
/// (new tables/indexes, no ALTER of existing tables) and were never captured by an EF
/// Core migration. EnsureCreated() (triggered by the KntDbContext constructor below)
/// remains the only mechanism that creates a brand-new database; this class only
/// covers databases that already exist with an older schema.
///
/// A new schema change is added here as a new entry in "Steps" plus a bump of
/// CurrentSchemaRevision, at the same time - ModelBuilderExtensions.Seed() reads
/// CurrentSchemaRevision directly for the seeded DB_VERSION, so a brand-new install (created
/// via EnsureCreated from the current model) and an upgraded install (brought up to date by
/// this class) end up seeded at the same DB_VERSION and this loop is then a no-op for both.
/// The SQL below is NOT regenerated from CurrentSchemaRevision - keep it byte-for-byte in sync
/// with ModelBuilderExtensions/the entity it targets by hand, every time either one changes.
/// </summary>
public static class KntSchemaUpdater
{
    public const int CurrentSchemaRevision = 11;

    private static readonly List<(int Revision, Action<KntDbContext, RepositoryRef> Apply)> Steps = new()
    {
        (2, AddTraceNotes),
        (3, UpdateSchemaV3),
        (4, UpdateSchemaV4),
        (5, AddRepositoryIdentity),
        (6, AddNoteTasksDateIndexes),
        (7, AddNoteChunks),
        (8, AddNoteChunksPendingIndex),
        (9, AddResourceDescriptionColumns),
        (10, UpdateSchemaV10),
        (11, AddHistoryColumns)
    };

    // KntRepositoryFactory.Create runs EnsureUpToDate on every repository construction, which for
    // Server means every scoped-per-request IKntRepository - without this cache that would mean one
    // extra DB roundtrip per HTTP request, forever, just to re-confirm what was already confirmed.
    // Keyed by connection string because ClientWin can have several RepositoryRefs (several open
    // databases) in the same process. A benign race on first use (two threads both missing the cache
    // and both running the check) is acceptable: EnsureUpToDate is idempotent by construction.
    private static readonly ConcurrentDictionary<string, bool> VerifiedConnectionStrings = new();

    /// <summary>
    /// Creates the database of a new repository, if it doesn't exist. Only for SQL Server, where opening a database that doesn't
    /// exist fails (Sqlite creates its file), and only when the user asks for a new repository: EnsureUpToDate runs each time
    /// one is opened, and a wrong name or a database that is missing must not leave a new empty one.
    /// </summary>
    public static void CreateDatabase(RepositoryRef repositoryRef)
    {
        if (repositoryRef.Provider != "Microsoft.Data.SqlClient")
            return;

        using var ctx = CreateContext(repositoryRef);
        ctx.Database.EnsureCreated();
    }

    public static void EnsureUpToDate(RepositoryRef repositoryRef)
    {
        if (VerifiedConnectionStrings.ContainsKey(repositoryRef.ConnectionString))
            return;

        using var ctx = CreateContext(repositoryRef);

        // Keep one physical connection open for the whole check, opened before EnsureCreated: EF's
        // default (non-kept-open) connection handling closes the connection between commands, which
        // for a non-shared-cache Sqlite "Data Source=:memory:" (used by some test doubles) would
        // destroy the database created by EnsureCreated before the read/write below ever ran.
        OpenConnection(ctx);
        ctx.Database.EnsureCreated();

        var stored = ReadStoredRevision(ctx);

        foreach (var step in Steps.OrderBy(s => s.Revision))
        {
            if (step.Revision <= stored)
                continue;

            step.Apply(ctx, repositoryRef);
            WriteStoredRevision(ctx, step.Revision);
            stored = step.Revision;
        }

        // Also for a database that is already at the current revision without having gone through step 5:
        // one created just above by EnsureCreated (seeded at CurrentSchemaRevision), or created elsewhere.
        AddRepositoryIdentity(ctx, repositoryRef);

        // Also for a new database: the columns of the documents' text are not in the EF model (see revision 10).
        AddDocumentTextColumns(ctx, repositoryRef);

        // Also for a new database: the versions of the history are not in the EF model, and the history starts now (revision 11).
        AddHistoryContentColumn(ctx, repositoryRef);
        AddHistoryStart(ctx);

        if (repositoryRef.Provider == "Microsoft.Data.Sqlite")
            UseWriteAheadLog(ctx);

        VerifiedConnectionStrings[repositoryRef.ConnectionString] = true;
    }

    // EF wraps the errors of SQL Server it considers transient, such as a database that doesn't exist, in one that only advises
    // 'EnableRetryOnFailure': the user is told the one of the server.
    private static void OpenConnection(KntDbContext ctx)
    {
        try
        {
            ctx.Database.OpenConnection();
        }
        catch (InvalidOperationException ex) when (ex.InnerException is DbException error)
        {
            throw new InvalidOperationException(error.Message, error);
        }
    }

    // Sqlite allows one writer at a time. In its default mode (rollback journal) concurrent writes, such as those of
    // several requests of the Server, failed at once with "database is locked"; in WAL mode readers don't block the
    // writer and writers wait their turn. The mode is kept in the database file: this sets it once and is a no-op
    // afterwards (and for an in-memory database, which stays "memory"). WAL adds the -wal and -shm files next to the
    // database and needs every process using it on the same machine: not for databases in network folders.
    private static void UseWriteAheadLog(KntDbContext ctx) =>
        ctx.Database.ExecuteSqlRaw("PRAGMA journal_mode=WAL;");

    private static KntDbContext CreateContext(RepositoryRef repositoryRef)
    {
        var optionsBuilder = new DbContextOptionsBuilder<KntDbContext>();

        if (repositoryRef.Provider == "Microsoft.Data.SqlClient")
            optionsBuilder.UseSqlServer(repositoryRef.ConnectionString);
        else if (repositoryRef.Provider == "Microsoft.Data.Sqlite")
        {
            optionsBuilder.UseSqlite(repositoryRef.ConnectionString);
            optionsBuilder.ConfigureWarnings(x => x.Ignore(RelationalEventId.AmbientTransactionWarning));
        }
        else
            throw new Exception("Data provider not suported (KntSchemaUpdater)");

        // EnsureCreated is called explicitly by EnsureUpToDate, after opening the connection - see
        // the comment there. This is still the only path in KNote that creates a brand-new database.
        return new KntDbContext(optionsBuilder.Options, ensureCreated: false);
    }

    private static int ReadStoredRevision(KntDbContext ctx)
    {
        var value = ctx.SystemValues
            .Where(v => v.Scope == "SYSTEM" && v.Key == "DB_VERSION")
            .Select(v => v.Value)
            .FirstOrDefault();

        // Every step's Revision is >= 1, so any value that isn't already one of our own integer
        // revisions - including every pre-existing "x.x.x.x" APP_VERSION-style value ever seeded,
        // which int.TryParse simply fails on - collapses to 0 here and is intentionally treated as
        // "older than every step, run them all". There is no need to figure out which legacy value
        // means what: every step is itself idempotent (IF NOT EXISTS/IF EXISTS guards), so running a
        // step that turns out to already be applied is a safe no-op, not just an unreachable case.
        return int.TryParse(value, out var revision) ? revision : 0;
    }

    private static void WriteStoredRevision(KntDbContext ctx, int revision)
    {
        var row = ctx.SystemValues.FirstOrDefault(v => v.Scope == "SYSTEM" && v.Key == "DB_VERSION");

        if (row == null)
        {
            ctx.SystemValues.Add(new Entities.SystemValue
            {
                SystemValueId = Guid.NewGuid(),
                Scope = "SYSTEM",
                Key = "DB_VERSION",
                Value = revision.ToString()
            });
        }
        else
        {
            row.Value = revision.ToString();
        }

        ctx.SaveChanges();
    }

    // Revision 2 - adds TraceNoteTypes/TraceNotes, widens TraceNotes' unique index from
    // (FromId, ToId) to (FromId, ToId, TraceNoteTypeId) (Fase 0, decision 1: several relations of
    // different TraceNoteTypeId are now allowed between the same pair of notes), and deletes the
    // APP_VERSION SystemValues row - dead data since it was first seeded, never read anywhere in the
    // codebase (confirmed with a full-repo search); ModelBuilderExtensions.Seed() no longer writes it
    // either, so this step is what removes it from every pre-existing database.
    //
    // Both entities have been part of the EF model since 2020/2021 (git blame), long before any real
    // KNote installation - EnsureCreated() already created TraceNoteTypes/TraceNotes, WITH THE OLD
    // (FromId, ToId) unique index, for every database that was first created since then. So for
    // virtually every real database the CREATE TABLE below is a no-op (kept only as a defensive
    // fallback for a database that genuinely predates 2020), and the DROP INDEX of the old
    // IX_TraceNotes_FromId_ToId is the step that actually matters: without it, the old, narrower
    // unique constraint would keep rejecting same-pair/different-type relations right alongside the
    // new index, silently defeating decision 1.
    //
    // DDL generated once from the EF model (Database.GenerateCreateScript(), one per provider) at the
    // time this step was written, then hand-adapted to be idempotent (IF NOT EXISTS/IF EXISTS). Must
    // match ModelBuilderExtensions' TraceNote/TraceNoteType configuration and the Entities/TraceNote.cs,
    // TraceNoteType.cs shape.
    private static void AddTraceNotes(KntDbContext ctx, RepositoryRef repositoryRef)
    {
        var sql = repositoryRef.Provider == "Microsoft.Data.SqlClient" ? AddTraceNotesSqlServer : AddTraceNotesSqlite;
        ctx.Database.ExecuteSqlRaw(sql);
    }

    private const string AddTraceNotesSqlServer = @"
DELETE FROM [SystemValues] WHERE [Scope] = 'SYSTEM' AND [Key] = 'APP_VERSION';

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'TraceNoteTypes')
BEGIN
    CREATE TABLE [TraceNoteTypes] (
        [TraceNoteTypeId] uniqueidentifier NOT NULL,
        [Name] nvarchar(256) NOT NULL,
        [Description] nvarchar(max) NULL,
        [Timestamp] rowversion NULL,
        CONSTRAINT [PK_TraceNoteTypes] PRIMARY KEY ([TraceNoteTypeId])
    );
END;

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_TraceNoteTypes_Name')
    CREATE UNIQUE INDEX [IX_TraceNoteTypes_Name] ON [TraceNoteTypes] ([Name]);

IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'TraceNotes')
BEGIN
    CREATE TABLE [TraceNotes] (
        [TraceNoteId] uniqueidentifier NOT NULL,
        [FromId] uniqueidentifier NOT NULL,
        [ToId] uniqueidentifier NOT NULL,
        [Order] int NOT NULL,
        [Weight] float NOT NULL,
        [TraceNoteTypeId] uniqueidentifier NULL,
        [Timestamp] rowversion NULL,
        CONSTRAINT [PK_TraceNotes] PRIMARY KEY ([TraceNoteId]),
        CONSTRAINT [FK_TraceNotes_Notes_FromId] FOREIGN KEY ([FromId]) REFERENCES [Notes] ([NoteId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TraceNotes_Notes_ToId] FOREIGN KEY ([ToId]) REFERENCES [Notes] ([NoteId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TraceNotes_TraceNoteTypes_TraceNoteTypeId] FOREIGN KEY ([TraceNoteTypeId]) REFERENCES [TraceNoteTypes] ([TraceNoteTypeId])
    );
END;

IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_TraceNotes_FromId_ToId')
    DROP INDEX [IX_TraceNotes_FromId_ToId] ON [TraceNotes];

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_TraceNotes_FromId_ToId_TraceNoteTypeId')
    CREATE UNIQUE INDEX [IX_TraceNotes_FromId_ToId_TraceNoteTypeId] ON [TraceNotes] ([FromId], [ToId], [TraceNoteTypeId]) WHERE [TraceNoteTypeId] IS NOT NULL;

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_TraceNotes_ToId')
    CREATE INDEX [IX_TraceNotes_ToId] ON [TraceNotes] ([ToId]);

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_TraceNotes_TraceNoteTypeId')
    CREATE INDEX [IX_TraceNotes_TraceNoteTypeId] ON [TraceNotes] ([TraceNoteTypeId]);
";

    private const string AddTraceNotesSqlite = @"
DELETE FROM ""SystemValues"" WHERE ""Scope"" = 'SYSTEM' AND ""Key"" = 'APP_VERSION';

CREATE TABLE IF NOT EXISTS ""TraceNoteTypes"" (
    ""TraceNoteTypeId"" TEXT NOT NULL CONSTRAINT ""PK_TraceNoteTypes"" PRIMARY KEY,
    ""Name"" TEXT NOT NULL,
    ""Description"" TEXT NULL,
    ""Timestamp"" BLOB NULL
);

CREATE UNIQUE INDEX IF NOT EXISTS ""IX_TraceNoteTypes_Name"" ON ""TraceNoteTypes"" (""Name"");

CREATE TABLE IF NOT EXISTS ""TraceNotes"" (
    ""TraceNoteId"" TEXT NOT NULL CONSTRAINT ""PK_TraceNotes"" PRIMARY KEY,
    ""FromId"" TEXT NOT NULL,
    ""ToId"" TEXT NOT NULL,
    ""Order"" INTEGER NOT NULL,
    ""Weight"" REAL NOT NULL,
    ""TraceNoteTypeId"" TEXT NULL,
    ""Timestamp"" BLOB NULL,
    CONSTRAINT ""FK_TraceNotes_Notes_FromId"" FOREIGN KEY (""FromId"") REFERENCES ""Notes"" (""NoteId"") ON DELETE RESTRICT,
    CONSTRAINT ""FK_TraceNotes_Notes_ToId"" FOREIGN KEY (""ToId"") REFERENCES ""Notes"" (""NoteId"") ON DELETE RESTRICT,
    CONSTRAINT ""FK_TraceNotes_TraceNoteTypes_TraceNoteTypeId"" FOREIGN KEY (""TraceNoteTypeId"") REFERENCES ""TraceNoteTypes"" (""TraceNoteTypeId"")
);

DROP INDEX IF EXISTS ""IX_TraceNotes_FromId_ToId"";
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_TraceNotes_FromId_ToId_TraceNoteTypeId"" ON ""TraceNotes"" (""FromId"", ""ToId"", ""TraceNoteTypeId"");
CREATE INDEX IF NOT EXISTS ""IX_TraceNotes_ToId"" ON ""TraceNotes"" (""ToId"");
CREATE INDEX IF NOT EXISTS ""IX_TraceNotes_TraceNoteTypeId"" ON ""TraceNotes"" (""TraceNoteTypeId"");
";

    // Revision 3:
    //  - KAttributes: replaces the unique index on (Name) with (Name, NoteTypeId) - see
    //    ModelBuilderExtensions and KntKAttributesSaveAsyncCommand's matching duplicate-Name check
    //    for global (NoteTypeId == null) attributes, which the new composite index can no longer
    //    catch by itself.
    //  - KEvents: drops the table - dead code, never had a repository/service/UI consumer.
    //  - KLogs: adds ActionType (nvarchar(64)/TEXT), to tag what kind of action produced each entry.
    //  - Notes: widens ContentType (64 -> 1024, matching NoteInfoDto's existing [MaxLength(1024)] -
    //    the entity was already narrower than what the DTO accepts) and InternalTags (256 -> 1024) to
    //    nvarchar(1024) on SQL Server. Sqlite needs no DDL for this part: its TEXT columns have no
    //    enforced length regardless of the declared VARCHAR(n)/CHAR(n) size (SQLite type affinity),
    //    so every existing Sqlite database already accepts values of any length in these columns.
    //
    // KLogs.ActionType is the first ADD COLUMN this updater has ever needed (revision 2 only added
    // new tables/indexes). Sqlite has no "ALTER TABLE ... ADD COLUMN IF NOT EXISTS", so unlike every
    // other step here it can't be a single idempotent SQL string for that one statement - see
    // AddKLogsActionTypeColumnIfMissingSqlite, which checks via PRAGMA table_info first. This matters
    // for a brand-new database too: EnsureCreated() already creates KLogs with ActionType from the
    // current model, so a blind ALTER would fail there with "duplicate column name".
    private static void UpdateSchemaV3(KntDbContext ctx, RepositoryRef repositoryRef)
    {
        if (repositoryRef.Provider == "Microsoft.Data.SqlClient")
        {
            ctx.Database.ExecuteSqlRaw(UpdateSchemaV3SqlServer);
        }
        else
        {
            ctx.Database.ExecuteSqlRaw(UpdateSchemaV3Sqlite);
            AddKLogsActionTypeColumnIfMissingSqlite(ctx);
        }
    }

    private static void AddKLogsActionTypeColumnIfMissingSqlite(KntDbContext ctx)
    {
        var connection = ctx.Database.GetDbConnection();

        using (var command = connection.CreateCommand())
        {
            command.CommandText = "PRAGMA table_info(\"KLogs\")";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                // PRAGMA table_info columns, in order: cid, name, type, notnull, dflt_value, pk.
                if (string.Equals(reader.GetString(1), "ActionType", StringComparison.OrdinalIgnoreCase))
                    return;
            }
        }

        ctx.Database.ExecuteSqlRaw(@"ALTER TABLE ""KLogs"" ADD COLUMN ""ActionType"" TEXT NULL;");
    }

    private const string UpdateSchemaV3SqlServer = @"
IF EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_KAttributes_Name')
    DROP INDEX [IX_KAttributes_Name] ON [KAttributes];

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_KAttributes_Name_NoteTypeId')
    CREATE UNIQUE INDEX [IX_KAttributes_Name_NoteTypeId] ON [KAttributes] ([Name], [NoteTypeId]);

IF EXISTS (SELECT * FROM sys.tables WHERE name = 'KEvents')
    DROP TABLE [KEvents];

IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('KLogs') AND name = 'ActionType')
    ALTER TABLE [KLogs] ADD [ActionType] nvarchar(64) NULL;

ALTER TABLE [Notes] ALTER COLUMN [ContentType] nvarchar(1024) NULL;
ALTER TABLE [Notes] ALTER COLUMN [InternalTags] nvarchar(1024) NULL;
";

    private const string UpdateSchemaV3Sqlite = @"
DROP INDEX IF EXISTS ""IX_KAttributes_Name"";
CREATE UNIQUE INDEX IF NOT EXISTS ""IX_KAttributes_Name_NoteTypeId"" ON ""KAttributes"" (""Name"", ""NoteTypeId"");

DROP TABLE IF EXISTS ""KEvents"";
";

    // Revision 4:
    //  - Renames two roles stored in Users.RoleDefinition (a comma-separated list of EnumRoles names,
    //    e.g. "Staff, Admin"), following the same rename of EnumRoles: Public -> Guest (a clearer name
    //    for the lowest, read-only role) and ProjecManager -> ProjectManager (typo fix).
    //    Plain REPLACE on the whole list is safe: no other role name contains "Public" or
    //    "ProjecManager" as a substring, and "ProjectManager" doesn't contain "ProjecManager" either, so
    //    running this step again over already-renamed rows is a no-op. The WHERE clause only avoids
    //    rewriting untouched rows.
    //  - Deletes the "owner" user that ModelBuilderExtensions.Seed() no longer creates: as a second
    //    Admin it would make every newly registered user a Guest (see KntUsersRegisterAsyncCommand).
    //    ClientWin used to rename it to the current Windows user right after creating a database, so it
    //    only survives in databases created by Server. It's matched by its seeded UserName and EMail
    //    (a renamed one no longer matches) and only deleted if nothing references it, so a seeded
    //    account somebody actually used is kept.
    // Same SQL for both providers (REPLACE/LIKE/NOT EXISTS exist in SQL Server and Sqlite alike).
    private static void UpdateSchemaV4(KntDbContext ctx, RepositoryRef repositoryRef)
    {
        ctx.Database.ExecuteSqlRaw(UpdateSchemaV4Sql);
    }

    private const string UpdateSchemaV4Sql = @"
UPDATE Users
SET RoleDefinition = REPLACE(REPLACE(RoleDefinition, 'ProjecManager', 'ProjectManager'), 'Public', 'Guest')
WHERE RoleDefinition LIKE '%Public%' OR RoleDefinition LIKE '%ProjecManager%';

DELETE FROM Users
WHERE UserName = 'owner' AND EMail = 'owner@mydomain.com'
    AND NOT EXISTS (SELECT 1 FROM Windows WHERE Windows.UserId = Users.UserId)
    AND NOT EXISTS (SELECT 1 FROM NoteTasks WHERE NoteTasks.UserId = Users.UserId)
    AND NOT EXISTS (SELECT 1 FROM KMessages WHERE KMessages.UserId = Users.UserId);
";

    // Revision 5 - the repository's identity, kept in the database instead of in each client's
    // configuration: DB_REPOSITORYID, a Guid given to the database once (ClientWin's key for it), and
    // DB_REPOSITORYNAME, the name the users see. The name is the one the RepositoryRef brings (the alias
    // of a ClientWin configuration written before this revision, the name typed when creating the
    // database, or Server's appsettings), or else the database's own name. Each row is only added if
    // missing, so this never changes an existing identity. Not seeded by ModelBuilderExtensions.Seed():
    // HasData is part of the EF model, built once per process, so every database created by the same
    // process would get the same Guid - and the name is not known there.
    private static void AddRepositoryIdentity(KntDbContext ctx, RepositoryRef repositoryRef)
    {
        var name = string.IsNullOrWhiteSpace(repositoryRef.Name) ? repositoryRef.GetDefaultName() : repositoryRef.Name.Trim();

        AddSystemValueIfMissing(ctx, KntConst.RepositoryIdKey, Guid.NewGuid().ToString());
        AddSystemValueIfMissing(ctx, KntConst.RepositoryNameKey, name);
    }

    // Revision 6 - indexes on NoteTasks.StartDate and EndDate, for the query of the time window of the tasks panel
    // (IKntNoteRepository.GetTasksPanel*), over years of tasks. Must match ModelBuilderExtensions' HasIndex of NoteTask
    // (the same names EF gives them, so a new database created by EnsureCreated already has them).
    private static void AddNoteTasksDateIndexes(KntDbContext ctx, RepositoryRef repositoryRef)
    {
        var sql = repositoryRef.Provider == "Microsoft.Data.SqlClient" ? AddNoteTasksDateIndexesSqlServer : AddNoteTasksDateIndexesSqlite;
        ctx.Database.ExecuteSqlRaw(sql);
    }

    private const string AddNoteTasksDateIndexesSqlServer = @"
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_NoteTasks_StartDate')
    CREATE INDEX [IX_NoteTasks_StartDate] ON [NoteTasks] ([StartDate]);

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_NoteTasks_EndDate')
    CREATE INDEX [IX_NoteTasks_EndDate] ON [NoteTasks] ([EndDate]);
";

    private const string AddNoteTasksDateIndexesSqlite = @"
CREATE INDEX IF NOT EXISTS ""IX_NoteTasks_StartDate"" ON ""NoteTasks"" (""StartDate"");
CREATE INDEX IF NOT EXISTS ""IX_NoteTasks_EndDate"" ON ""NoteTasks"" (""EndDate"");
";

    // Revision 7 - the NoteChunks table of the semantic index (KNote Atlas): the fragments of each note with their
    // vector, per embedding model. Generated with GenerateCreateScript() from the EF model (Entities/NoteChunk.cs and
    // ModelBuilderExtensions' NoteChunk configuration) and made idempotent by hand. With Page since revision 10, as the model
    // has it: a database that comes from before 7 gets the table as a new one (revision 10 adds it to the existing tables).
    private static void AddNoteChunks(KntDbContext ctx, RepositoryRef repositoryRef)
    {
        var sql = repositoryRef.Provider == "Microsoft.Data.SqlClient" ? AddNoteChunksSqlServer : AddNoteChunksSqlite;
        ctx.Database.ExecuteSqlRaw(sql);
    }

    private const string AddNoteChunksSqlServer = @"
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'NoteChunks')
BEGIN
    CREATE TABLE [NoteChunks] (
        [NoteChunkId] uniqueidentifier NOT NULL,
        [NoteId] uniqueidentifier NOT NULL,
        [SourceType] int NOT NULL,
        [SourceId] uniqueidentifier NOT NULL,
        [ChunkIndex] int NOT NULL,
        [Page] int NULL,
        [Content] nvarchar(max) NOT NULL,
        [ContentHash] nvarchar(64) NOT NULL,
        [SourceHash] nvarchar(64) NOT NULL,
        [Stale] bit NOT NULL,
        [Model] nvarchar(256) NOT NULL,
        [Dimensions] int NOT NULL,
        [Vector] varbinary(max) NOT NULL,
        [IndexedDateTime] datetime2 NOT NULL,
        CONSTRAINT [PK_NoteChunks] PRIMARY KEY ([NoteChunkId]),
        CONSTRAINT [FK_NoteChunks_Notes_NoteId] FOREIGN KEY ([NoteId]) REFERENCES [Notes] ([NoteId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_NoteChunks_NoteId_SourceType_SourceId_ChunkIndex_Model')
    CREATE UNIQUE INDEX [IX_NoteChunks_NoteId_SourceType_SourceId_ChunkIndex_Model] ON [NoteChunks] ([NoteId], [SourceType], [SourceId], [ChunkIndex], [Model]);
";

    private const string AddNoteChunksSqlite = @"
CREATE TABLE IF NOT EXISTS ""NoteChunks"" (
    ""NoteChunkId"" TEXT NOT NULL CONSTRAINT ""PK_NoteChunks"" PRIMARY KEY,
    ""NoteId"" TEXT NOT NULL,
    ""SourceType"" INTEGER NOT NULL,
    ""SourceId"" TEXT NOT NULL,
    ""ChunkIndex"" INTEGER NOT NULL,
    ""Page"" INTEGER NULL,
    ""Content"" TEXT NOT NULL,
    ""ContentHash"" TEXT NOT NULL,
    ""SourceHash"" TEXT NOT NULL,
    ""Stale"" INTEGER NOT NULL,
    ""Model"" TEXT NOT NULL,
    ""Dimensions"" INTEGER NOT NULL,
    ""Vector"" BLOB NOT NULL,
    ""IndexedDateTime"" TEXT NOT NULL,
    CONSTRAINT ""FK_NoteChunks_Notes_NoteId"" FOREIGN KEY (""NoteId"") REFERENCES ""Notes"" (""NoteId"") ON DELETE CASCADE
);

CREATE UNIQUE INDEX IF NOT EXISTS ""IX_NoteChunks_NoteId_SourceType_SourceId_ChunkIndex_Model"" ON ""NoteChunks"" (""NoteId"", ""SourceType"", ""SourceId"", ""ChunkIndex"", ""Model"");
";

    // Revision 8 - the index of the pending notes of the semantic index (IKntSemanticIndexRepository.GetPendingNoteIdsAsync,
    // GetIndexSummaryAsync): it covers their query, so it does not read the rows of NoteChunks, which are wide (the vector
    // is in them). Must match ModelBuilderExtensions' HasIndex of NoteChunk.
    private static void AddNoteChunksPendingIndex(KntDbContext ctx, RepositoryRef repositoryRef)
    {
        var sql = repositoryRef.Provider == "Microsoft.Data.SqlClient" ? AddNoteChunksPendingIndexSqlServer : AddNoteChunksPendingIndexSqlite;
        ctx.Database.ExecuteSqlRaw(sql);
    }

    private const string AddNoteChunksPendingIndexSqlServer = @"
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_NoteChunks_Model_NoteId_Stale_IndexedDateTime')
    CREATE INDEX [IX_NoteChunks_Model_NoteId_Stale_IndexedDateTime] ON [NoteChunks] ([Model], [NoteId], [Stale], [IndexedDateTime]);
";

    private const string AddNoteChunksPendingIndexSqlite = @"
CREATE INDEX IF NOT EXISTS ""IX_NoteChunks_Model_NoteId_Stale_IndexedDateTime"" ON ""NoteChunks"" (""Model"", ""NoteId"", ""Stale"", ""IndexedDateTime"");
";

    // Revision 9 - who wrote the description of a resource (KNote Atlas, stage 4, D12): DescriptionByUser (locked, a
    // person's) and DescriptionModel (the model that wrote it). Must match Entities/Resource.cs. The existing rows take
    // false: their descriptions are not locked. Sqlite has no ADD COLUMN IF NOT EXISTS (see revision 3): a new database
    // already has the columns from the EF model.
    private static void AddResourceDescriptionColumns(KntDbContext ctx, RepositoryRef repositoryRef)
    {
        if (repositoryRef.Provider == "Microsoft.Data.SqlClient")
        {
            ctx.Database.ExecuteSqlRaw(AddResourceDescriptionColumnsSqlServer);
            return;
        }

        AddColumnIfMissingSqlite(ctx, "Resources", "DescriptionByUser", "INTEGER NOT NULL DEFAULT 0");
        AddColumnIfMissingSqlite(ctx, "Resources", "DescriptionModel", "TEXT NULL");
    }

    private const string AddResourceDescriptionColumnsSqlServer = @"
IF COL_LENGTH('Resources', 'DescriptionByUser') IS NULL
    ALTER TABLE [Resources] ADD [DescriptionByUser] bit NOT NULL CONSTRAINT [DF_Resources_DescriptionByUser] DEFAULT CAST(0 AS bit);

IF COL_LENGTH('Resources', 'DescriptionModel') IS NULL
    ALTER TABLE [Resources] ADD [DescriptionModel] nvarchar(256) NULL;
";

    // Revision 10 - the text read of the documents (KNote Atlas, stage 4, D2): Resources.ExtractedText and ExtractedState
    // (EnumExtractedState), and NoteChunks.Page (D8). ExtractedText and ExtractedState are NOT in the EF model, on purpose: EF
    // reads the whole rows of Resources (a note with its resources, saving a note), and the text of a document can be of
    // hundreds of pages; the repositories read and write them with SQL of their own. So EnsureCreated doesn't make them, and
    // this runs for every database (EnsureUpToDate). NoteChunks.Page is in the model (Entities/NoteChunk.cs): this adds it to
    // the databases made before.
    private static void UpdateSchemaV10(KntDbContext ctx, RepositoryRef repositoryRef)
    {
        AddDocumentTextColumns(ctx, repositoryRef);
        MarkNotesWithDocumentsStale(ctx);
    }

    // The notes already indexed that have documents are indexed again, to read them (their other fragments keep their vectors,
    // by ContentHash). Only when a database comes to revision 10: nothing else tells the index that its rules changed.
    private static void MarkNotesWithDocumentsStale(KntDbContext ctx) =>
        ctx.Database.ExecuteSqlRaw(MarkNotesWithDocumentsStaleSql);

    // The formats of DocumentTextRules.FormatOf, by type or by name.
    private const string MarkNotesWithDocumentsStaleSql = @"
UPDATE NoteChunks SET Stale = 1 WHERE NoteId IN (SELECT NoteId FROM Resources WHERE
    LOWER(Name) LIKE '%.pdf' OR LOWER(Name) LIKE '%.docx' OR LOWER(Name) LIKE '%.odt' OR LOWER(Name) LIKE '%.txt'
    OR LOWER(Name) LIKE '%.md' OR LOWER(Name) LIKE '%.markdown'
    OR LOWER(FileType) IN ('application/pdf', 'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
        'application/vnd.oasis.opendocument.text', 'text/plain', 'text/markdown', 'text/x-markdown'));
";

    private static void AddDocumentTextColumns(KntDbContext ctx, RepositoryRef repositoryRef)
    {
        if (repositoryRef.Provider == "Microsoft.Data.SqlClient")
        {
            ctx.Database.ExecuteSqlRaw(AddDocumentTextColumnsSqlServer);
            return;
        }

        AddColumnIfMissingSqlite(ctx, "Resources", "ExtractedText", "TEXT NULL");
        AddColumnIfMissingSqlite(ctx, "Resources", "ExtractedState", "INTEGER NOT NULL DEFAULT 0");
        AddColumnIfMissingSqlite(ctx, "NoteChunks", "Page", "INTEGER NULL");
    }

    private const string AddDocumentTextColumnsSqlServer = @"
IF COL_LENGTH('Resources', 'ExtractedText') IS NULL
    ALTER TABLE [Resources] ADD [ExtractedText] nvarchar(max) NULL;

IF COL_LENGTH('Resources', 'ExtractedState') IS NULL
    ALTER TABLE [Resources] ADD [ExtractedState] int NOT NULL CONSTRAINT [DF_Resources_ExtractedState] DEFAULT 0;

IF COL_LENGTH('NoteChunks', 'Page') IS NULL
    ALTER TABLE [NoteChunks] ADD [Page] int NULL;
";

    // Revision 11 - the history of the notes: KLogs, which existed and nothing wrote, gets who, from where, the last change of
    // the session, what changed and what the entity was called (Entities/KLog.cs), the indexes of the history of an entity and
    // of a period (ModelBuilderExtensions), PreviousContent (the version, NOT in the EF model, as revision 10's text: it runs for
    // every database) and the date the history starts (H13).
    private static void AddHistoryColumns(KntDbContext ctx, RepositoryRef repositoryRef)
    {
        if (repositoryRef.Provider == "Microsoft.Data.SqlClient")
            ctx.Database.ExecuteSqlRaw(AddHistoryColumnsSqlServer);
        else
        {
            AddColumnIfMissingSqlite(ctx, "KLogs", "LastDateTime", "TEXT NOT NULL DEFAULT '0001-01-01 00:00:00'");
            AddColumnIfMissingSqlite(ctx, "KLogs", "UserName", "TEXT NULL");
            AddColumnIfMissingSqlite(ctx, "KLogs", "Origin", "TEXT NULL");
            AddColumnIfMissingSqlite(ctx, "KLogs", "Fields", "INTEGER NOT NULL DEFAULT 0");
            AddColumnIfMissingSqlite(ctx, "KLogs", "ChangeDetails", "TEXT NULL");
            AddColumnIfMissingSqlite(ctx, "KLogs", "EntityTitle", "TEXT NULL");
            AddColumnIfMissingSqlite(ctx, "KLogs", "PreviousContentSize", "INTEGER NULL");
            ctx.Database.ExecuteSqlRaw(AddHistoryIndexesSqlite);
        }

        AddHistoryContentColumn(ctx, repositoryRef);
        AddHistoryStart(ctx);
    }

    private const string AddHistoryColumnsSqlServer = @"
IF COL_LENGTH('KLogs', 'LastDateTime') IS NULL
    ALTER TABLE [KLogs] ADD [LastDateTime] datetime2 NOT NULL CONSTRAINT [DF_KLogs_LastDateTime] DEFAULT '0001-01-01T00:00:00.0000000';

IF COL_LENGTH('KLogs', 'UserName') IS NULL
    ALTER TABLE [KLogs] ADD [UserName] nvarchar(256) NULL;

IF COL_LENGTH('KLogs', 'Origin') IS NULL
    ALTER TABLE [KLogs] ADD [Origin] nvarchar(32) NULL;

IF COL_LENGTH('KLogs', 'Fields') IS NULL
    ALTER TABLE [KLogs] ADD [Fields] int NOT NULL CONSTRAINT [DF_KLogs_Fields] DEFAULT 0;

IF COL_LENGTH('KLogs', 'ChangeDetails') IS NULL
    ALTER TABLE [KLogs] ADD [ChangeDetails] nvarchar(max) NULL;

IF COL_LENGTH('KLogs', 'EntityTitle') IS NULL
    ALTER TABLE [KLogs] ADD [EntityTitle] nvarchar(512) NULL;

IF COL_LENGTH('KLogs', 'PreviousContentSize') IS NULL
    ALTER TABLE [KLogs] ADD [PreviousContentSize] int NULL;
";

    // Separate batches: SQL Server compiles a batch before running it, and the new columns don't exist yet in the one above.
    private const string AddHistoryIndexesSqlServer = @"
IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_KLogs_EntityName_EntityId_LastDateTime' AND object_id = OBJECT_ID('KLogs'))
    CREATE INDEX [IX_KLogs_EntityName_EntityId_LastDateTime] ON [KLogs] ([EntityName], [EntityId], [LastDateTime]);

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_KLogs_LastDateTime' AND object_id = OBJECT_ID('KLogs'))
    CREATE INDEX [IX_KLogs_LastDateTime] ON [KLogs] ([LastDateTime]);
";

    private const string AddHistoryIndexesSqlite = @"
CREATE INDEX IF NOT EXISTS ""IX_KLogs_EntityName_EntityId_LastDateTime"" ON ""KLogs"" (""EntityName"", ""EntityId"", ""LastDateTime"");
CREATE INDEX IF NOT EXISTS ""IX_KLogs_LastDateTime"" ON ""KLogs"" (""LastDateTime"");
";

    private static void AddHistoryContentColumn(KntDbContext ctx, RepositoryRef repositoryRef)
    {
        if (repositoryRef.Provider == "Microsoft.Data.SqlClient")
        {
            ctx.Database.ExecuteSqlRaw(@"
IF COL_LENGTH('KLogs', 'PreviousContent') IS NULL
    ALTER TABLE [KLogs] ADD [PreviousContent] nvarchar(max) NULL;
");
            ctx.Database.ExecuteSqlRaw(AddHistoryIndexesSqlServer);
            return;
        }

        AddColumnIfMissingSqlite(ctx, "KLogs", "PreviousContent", "TEXT NULL");
    }

    // The day the history starts (H13): what changed before is not in it. Only added if missing.
    private static void AddHistoryStart(KntDbContext ctx) =>
        AddSystemValueIfMissing(ctx, KntConst.HistoryStartKey, DateTime.Now.ToString("s", System.Globalization.CultureInfo.InvariantCulture));

    private static void AddColumnIfMissingSqlite(KntDbContext ctx, string table, string column, string definition)
    {
        var connection = ctx.Database.GetDbConnection();

        using (var command = connection.CreateCommand())
        {
            command.CommandText = $"PRAGMA table_info(\"{table}\")";
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                    return;
            }
        }

        // Only constants of this class reach here: no value from outside.
        var sql = "ALTER TABLE \"" + table + "\" ADD COLUMN \"" + column + "\" " + definition + ";";
        ctx.Database.ExecuteSqlRaw(sql);
    }

    private static void AddSystemValueIfMissing(KntDbContext ctx, string key, string value)
    {
        var scope = KntConst.SystemScope;
        if (ctx.SystemValues.Any(v => v.Scope == scope && v.Key == key))
            return;

        ctx.SystemValues.Add(new Entities.SystemValue
        {
            SystemValueId = Guid.NewGuid(),
            Scope = scope,
            Key = key,
            Value = value
        });

        try
        {
            ctx.SaveChanges();
        }
        catch (DbUpdateException)
        {
            // Another process (or request) added it first, rejected by the unique index on Scope+Key:
            // the value already there is the one that counts.
            ctx.ChangeTracker.Clear();
            if (!ctx.SystemValues.Any(v => v.Scope == scope && v.Key == key))
                throw;
        }
    }
}
