using KNote.Model;
using KNote.Tests.Helpers;

namespace KNote.Tests.RepositoryParityTests;

/// <summary>
/// IKntSystemValuesRepository.TryReplaceAsync (the table of the background jobs, JOBS/STATE): it writes only if the value stored is still
/// the expected one (or there is none, with null), the same in Dapper and EF; of two at once with the same expected value, one wins.
/// </summary>
[TestClass]
public class SystemValueReplaceParityTests
{
    private const string Scope = "JOBS";
    private const string Key = "STATE:Test";

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ItWritesOnlyIfTheValueIsTheExpectedOne(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repo = db.CreateRepository(orm);

        Assert.IsTrue((await repo.SystemValues.TryReplaceAsync(Scope, Key, null, "one")).Entity, "created");
        Assert.IsFalse((await repo.SystemValues.TryReplaceAsync(Scope, Key, null, "other")).Entity, "it exists: not created again");
        Assert.IsFalse((await repo.SystemValues.TryReplaceAsync(Scope, Key, "two", "three")).Entity, "not the expected value");
        Assert.IsTrue((await repo.SystemValues.TryReplaceAsync(Scope, Key, "one", "two")).Entity);
        Assert.IsFalse((await repo.SystemValues.TryReplaceAsync("JOBS", "STATE:Other", "two", "x")).Entity, "another key");

        Assert.AreEqual("two", (await repo.SystemValues.GetAsync(Scope, Key)).Entity.Value);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task OfTwoAtOnce_OneWins(string orm)
    {
        using var db = new RepositoryTestDatabase();
        using var repoA = db.CreateRepository(orm);
        using var repoB = db.CreateRepository(orm);
        await repoA.SystemValues.TryReplaceAsync(Scope, Key, null, "start");

        for (var round = 0; round < 5; round++)
        {
            var expected = (await repoA.SystemValues.GetAsync(Scope, Key)).Entity.Value;
            var created = await AtOnce(
                () => repoA.SystemValues.TryReplaceAsync(Scope, Key, expected, $"A{round}"),
                () => repoB.SystemValues.TryReplaceAsync(Scope, Key, expected, $"B{round}"));

            Assert.AreEqual(1, created.Count(r => r.Entity), $"round {round}");
            var stored = (await repoA.SystemValues.GetAsync(Scope, Key)).Entity.Value;
            Assert.AreEqual(created[0].Entity ? $"A{round}" : $"B{round}", stored);
        }

        var inserted = await AtOnce(
            () => repoA.SystemValues.TryReplaceAsync(Scope, "STATE:New", null, "A"),
            () => repoB.SystemValues.TryReplaceAsync(Scope, "STATE:New", null, "B"));
        Assert.AreEqual(1, inserted.Count(r => r.Entity), "two creating the same key: one wins");
    }

    // Both calls on real threads, released together.
    private static async Task<Result<bool>[]> AtOnce(Func<Task<Result<bool>>> first, Func<Task<Result<bool>>> second)
    {
        using var gate = new ManualResetEventSlim(false);
        var a = Task.Run(async () => { gate.Wait(); return await first(); });
        var b = Task.Run(async () => { gate.Wait(); return await second(); });
        gate.Set();
        return await Task.WhenAll(a, b);
    }
}
