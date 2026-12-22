using KNote.Ai;
using KNote.Ai.Resources;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Tests.Helpers;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The guide of the AI assistant against the tools of KNoteAiTools: every tool the assistant has is described in a group, and every
/// tool of a group is one of them (a new tool fails here until it is in AiAssistantGuide). GetGuideAsync works out the guide from what
/// the repository offers now, with its name.
/// </summary>
[TestClass]
public class AiAssistantGuideToolsTests
{
    private sealed class NoHost : IKNoteAiToolsHost
    {
        public Task<AiNoteDestination> GetNewNoteDestinationAsync() => Task.FromResult<AiNoteDestination>(null!);
        public void OnNoteCreated(IKntService service, NoteExtendedDto note, bool openEditor = true) { }
    }

    private static async Task<SemanticIndexFixture> FixtureAsync()
    {
        var fixture = await SemanticIndexFixture.CreateAsync("Dapper");
        fixture.Service.UserIdentityName = (await fixture.Service.Users.GetAsync(fixture.UserId)).Entity.UserName;
        return fixture;
    }

    [TestMethod]
    public async Task EveryToolOfTheAssistant_IsInTheGuide_AndTheGuideOnlyNamesTools()
    {
        using var fixture = await FixtureAsync();

        var tools = new KNoteAiTools(fixture.Service, new NoHost()).GetTools().Select(t => t.Name).ToHashSet();
        var described = AiAssistantGuide.DescribedTools.ToList();

        CollectionAssert.AreEquivalent(tools.ToList(), described.Distinct().ToList(),
            $"Not in the guide: {string.Join(", ", tools.Except(described))}. Not tools: {string.Join(", ", described.Except(tools))}.");
        Assert.AreEqual(described.Count, described.Distinct().Count(), "A tool is in one group only.");
    }

    [TestMethod]
    public async Task GetGuideAsync_SaysWhatTheRepositoryOffersNow_WithItsName()
    {
        using var fixture = await FixtureAsync();
        var tools = new KNoteAiTools(fixture.Service, new NoHost());

        var before = await tools.GetGuideAsync(supportsWebSearch: false);
        await fixture.AddNoteAsync("Spectrum", "The ZX Spectrum was a home computer.");
        await fixture.RunAsync();
        var after = await tools.GetGuideAsync(supportsWebSearch: true);

        Assert.AreEqual(fixture.Service.RepositoryRef.Name, before.RepositoryName);
        CollectionAssert.Contains(before.Groups.Single(g => g.Id == AiAssistantGuide.Find).Limits, AiTexts.AiAssistantGuide_LimitSearchByMeaning);
        CollectionAssert.DoesNotContain(after.Groups.Single(g => g.Id == AiAssistantGuide.Find).Limits, AiTexts.AiAssistantGuide_LimitSearchByMeaning);
        // NoHost cannot start the runs of documents and extractions.
        CollectionAssert.Contains(after.Groups.Single(g => g.Id == AiAssistantGuide.Documents).Limits, AiTexts.AiAssistantGuide_LimitDocumentRuns);
        CollectionAssert.Contains(after.Groups.Single(g => g.Id == AiAssistantGuide.Knowledge).Limits, AiTexts.AiAssistantGuide_LimitExtractions);
        Assert.IsFalse(before.Groups.Single(g => g.Id == AiAssistantGuide.Internet).Available);
        Assert.IsTrue(after.Groups.Single(g => g.Id == AiAssistantGuide.Internet).Available);
        Assert.IsTrue(after.Groups.Single(g => g.Id == AiAssistantGuide.Write).Available);
    }
}
