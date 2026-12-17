using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Service.Services;
using KNote.Tests.Helpers;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The terms proposed for the glossary (KNote Atlas, stage 5, K21-K23) with a real repository: the ones a card gives when it is written, the
/// other name of a card a person proposes, and accepting (the glossary changed by who accepts) and dismissing.
/// </summary>
[TestClass]
public class GlossaryProposalsServiceTests
{
    private const string Cpc = "amstrad cpc computer history colour monitor";
    private const string Terms = "- AMSDOS | The disk system of the CPC | AMS-DOS | (#{0})\n- Invented | Not in the notes | | (#{0})";

    // A card written as the AI would, with these terms.
    private static async Task<Result<NoteDto>> WriteCardAsync(SemanticIndexFixture fixture, Guid cardId, int cited, string terms)
    {
        var request = new KnowledgeCardRequestDto { NoteId = cardId, Rewrite = true };
        var prepared = await fixture.Service.Knowledge.PrepareCardAsync(request);
        Assert.IsTrue(prepared.IsValid, prepared.ErrorMessage);
        return await fixture.Service.Knowledge.SaveCardAsync(new KnowledgeCardSaveDto
        {
            Request = request, Model = "fake-llm", CurrentState = "A computer.", Facts = $"- It was a computer (#{cited}).",
            GlossaryTerms = string.Format(terms, cited), Prepared = prepared.Entity, Calls = 1
        });
    }

    private static async Task<(NoteDto Source, NoteDto Card)> CardAsync(SemanticIndexFixture fixture)
    {
        var source = await fixture.AddNoteAsync("CPC disks", $"The Amstrad CPC: {Cpc}. Its disks used AMSDOS, written AMS-DOS at first.");
        await fixture.RunAsync();
        var card = await fixture.Service.Knowledge.CreateCardAsync(new KnowledgeCardNewDto { Name = "Amstrad CPC" });
        Assert.IsTrue(card.IsValid, card.ErrorMessage);
        return (source, card.Entity);
    }

    private static async Task<string> GlossaryAsync(SemanticIndexFixture fixture)
    {
        var info = (await fixture.Service.AtlasContext.GetGlossaryInfoAsync()).Entity;
        return info.Note == null ? null! : (await fixture.Service.Notes.GetAsync(info.Note.NoteId)).Entity.Description;
    }

    private static async Task<List<GlossaryProposalDto>> WaitingAsync(SemanticIndexFixture fixture) =>
        (await fixture.Service.AtlasContext.GetGlossaryProposalsAsync()).Entity;

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task ACardWritten_ProposesItsTerms_AndAccepted_TheyAreInTheGlossary_WithoutThemInTheCard(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var (source, card) = await CardAsync(fixture);

        var written = await WriteCardAsync(fixture, card.NoteId, source.NoteNumber, Terms);

        Assert.IsTrue(written.IsValid, written.ErrorMessage);
        Assert.IsFalse(written.Entity.Description.Contains("AMSDOS"), "never in the card");
        var proposal = (await WaitingAsync(fixture)).Single();
        Assert.AreEqual(("AMSDOS", "The disk system of the CPC", source.NoteId, card.NoteNumber),
            (proposal.Term, proposal.Meaning, proposal.Notes.Single().NoteId, proposal.Card.NoteNumber));
        Assert.IsNull(await GlossaryAsync(fixture), "nothing is in the glossary until a person accepts it");
        var prepared = await fixture.Service.Knowledge.PrepareCardAsync(new KnowledgeCardRequestDto { NoteId = card.NoteId, Rewrite = true });
        CollectionAssert.AreEqual(new[] { "AMSDOS" }, prepared.Entity.KnownTerms, "the AI is told not to propose it again");

        var left = await fixture.Service.AtlasContext.AcceptGlossaryProposalAsync(new GlossaryProposalAcceptDto { Key = proposal.Key });

        Assert.IsTrue(left.IsValid, left.ErrorMessage);
        Assert.IsEmpty(left.Entity);
        StringAssert.EndsWith((await GlossaryAsync(fixture)).TrimEnd(), "| AMSDOS | The disk system of the CPC | AMS-DOS |");
        Assert.IsTrue((await WriteCardAsync(fixture, card.NoteId, source.NoteNumber, Terms)).IsValid);
        Assert.IsEmpty(await WaitingAsync(fixture), "in the glossary: not proposed again");
        var again = await fixture.Service.AtlasContext.AcceptGlossaryProposalAsync(new GlossaryProposalAcceptDto { Key = proposal.Key });
        Assert.AreEqual(KntGlossaryTexts.NotThere, again.ErrorMessage);
    }

    [TestMethod]
    public async Task Edited_TheGlossaryHasWhatThePersonWrote_AndTheOneProposedDoesNotComeBack()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        var (source, card) = await CardAsync(fixture);
        await WriteCardAsync(fixture, card.NoteId, source.NoteNumber, Terms);

        var wrong = await fixture.Service.AtlasContext.AcceptGlossaryProposalAsync(new GlossaryProposalAcceptDto { Key = "amsdos", Term = "a, b" });
        Assert.IsFalse(wrong.IsValid);
        var empty = await fixture.Service.AtlasContext.AcceptGlossaryProposalAsync(new GlossaryProposalAcceptDto { Key = "amsdos", Meaning = " " });
        Assert.AreEqual(KntGlossaryTexts.MeaningRequired("AMSDOS"), empty.ErrorMessage);
        Assert.AreEqual(1, (await WaitingAsync(fixture)).Count);

        var left = await fixture.Service.AtlasContext.AcceptGlossaryProposalAsync(new GlossaryProposalAcceptDto
        {
            Key = "amsdos", Term = "Amstrad DOS", Meaning = "Its disk system", AlsoWrittenAs = []
        });

        Assert.IsTrue(left.IsValid, left.ErrorMessage);
        StringAssert.Contains(await GlossaryAsync(fixture), "| Amstrad DOS | Its disk system | |");
        await WriteCardAsync(fixture, card.NoteId, source.NoteNumber, Terms);
        Assert.IsEmpty(await WaitingAsync(fixture));
    }

    [TestMethod]
    public async Task Dismissed_ItDoesNotComeBack()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        var (source, card) = await CardAsync(fixture);
        await WriteCardAsync(fixture, card.NoteId, source.NoteNumber, Terms);

        var left = await fixture.Service.AtlasContext.DismissGlossaryProposalAsync("amsdos");

        Assert.IsTrue(left.IsValid, left.ErrorMessage);
        Assert.IsEmpty(left.Entity);
        await WriteCardAsync(fixture, card.NoteId, source.NoteNumber, Terms);
        Assert.IsEmpty(await WaitingAsync(fixture));
        Assert.AreEqual(KntGlossaryTexts.NotThere, (await fixture.Service.AtlasContext.DismissGlossaryProposalAsync("amsdos")).ErrorMessage);
    }

    [TestMethod]
    [DataRow("Dapper")]
    [DataRow("EntityFramework")]
    public async Task TheNameOfACandidate_ProposedAsAVariantOfTheCard_WithOrWithoutItsTermInTheGlossary(string orm)
    {
        using var fixture = await SemanticIndexFixture.CreateAsync(orm);
        var (source, card) = await CardAsync(fixture);
        async Task ProposeAsync(string name, bool variant)
        {
            Assert.IsTrue(await KntKnowledgeCandidates.AddProposalAsync(fixture.Service, new KnowledgeCandidateDto
            {
                Key = KnowledgeCandidateRules.Key(name), Name = name, Source = EnumKnowledgeCandidateSource.Extraction, NoteIds = { source.NoteId }
            }));
            var added = await fixture.Service.Knowledge.AddNotesToCardAsync(new KnowledgeAddNotesDto
            {
                CardNoteId = card.NoteId, CandidateKey = KnowledgeCandidateRules.Key(name), ProposeVariant = variant
            });
            Assert.IsTrue(added.IsValid, added.ErrorMessage);
            Assert.AreEqual(variant, added.Entity.VariantProposed);
        }

        await ProposeAsync("The old CPC", variant: false);
        Assert.IsEmpty(await WaitingAsync(fixture), "only if the person asks for it");
        await ProposeAsync("CPC 464", variant: true);
        await ProposeAsync("Arnold", variant: true);

        var waiting = await WaitingAsync(fixture);
        CollectionAssert.AreEqual(new[] { "Arnold", "CPC 464" }, waiting.Select(p => p.Term).ToList());
        Assert.IsTrue(waiting.All(p => p.VariantOf == "Amstrad CPC" && p.NeedsMeaning && p.ProposedBy == fixture.Service.UserIdentityName));

        // Its term is not in the glossary: its row, with the meaning the person writes; then, the other one only goes to its cell.
        var without = await fixture.Service.AtlasContext.AcceptGlossaryProposalAsync(new GlossaryProposalAcceptDto { Key = "arnold" });
        Assert.AreEqual(KntGlossaryTexts.MeaningRequired("Amstrad CPC"), without.ErrorMessage);
        var first = await fixture.Service.AtlasContext.AcceptGlossaryProposalAsync(new GlossaryProposalAcceptDto { Key = "arnold", Meaning = "A home computer" });
        Assert.IsTrue(first.IsValid, first.ErrorMessage);
        Assert.IsFalse(first.Entity.Single().NeedsMeaning);
        var second = await fixture.Service.AtlasContext.AcceptGlossaryProposalAsync(new GlossaryProposalAcceptDto { Key = "cpc 464", Meaning = "Never used" });

        Assert.IsTrue(second.IsValid, second.ErrorMessage);
        StringAssert.EndsWith((await GlossaryAsync(fixture)).TrimEnd(), "|---|---|---|\r\n| Amstrad CPC | A home computer | Arnold, CPC 464 |");
    }

    [TestMethod]
    public async Task TwoPeopleAtOnce_NoTermIsLost_AndAnHtmlGlossaryIsNotChanged()
    {
        using var fixture = await SemanticIndexFixture.CreateAsync();
        var (_, card) = await CardAsync(fixture);
        var many = await fixture.AddNoteAsync("CPC words", $"Amstrad CPC {Cpc}: Alpha1 Alpha2 Alpha3 Alpha4 Alpha5");
        await fixture.RunAsync();
        await WriteCardAsync(fixture, card.NoteId, many.NoteNumber, string.Join("\n", Enumerable.Range(1, 5).Select(i => $"- Alpha{i} | Word {i} | | (#{{0}})")));
        var keys = (await WaitingAsync(fixture)).Select(p => p.Key).ToList();
        Assert.AreEqual(5, keys.Count);

        var accepted = await Task.WhenAll(keys.Take(4).Select(async key =>
        {
            using var service = new KntService(fixture.Db.CreateRepository("Dapper")) { UserIdentityName = fixture.Service.UserIdentityName };
            return await service.AtlasContext.AcceptGlossaryProposalAsync(new GlossaryProposalAcceptDto { Key = key });
        }));

        Assert.IsTrue(accepted.All(r => r.IsValid), string.Join(" ", accepted.Select(r => r.ErrorMessage)));
        Assert.AreEqual(4, (await fixture.Service.AtlasContext.GetGlossaryInfoAsync()).Entity.Terms);

        var glossary = (await fixture.Service.AtlasContext.CreateGlossaryAsync()).Entity;
        glossary.ContentType = "html";
        glossary.Description = "<p>By hand</p>";
        Assert.IsTrue((await fixture.Service.Notes.SaveAsync(glossary)).IsValid);
        var html = await fixture.Service.AtlasContext.AcceptGlossaryProposalAsync(new GlossaryProposalAcceptDto { Key = keys[4] });
        Assert.AreEqual(KntGlossaryTexts.Html(glossary.NoteNumber), html.ErrorMessage);
        Assert.AreEqual(1, (await WaitingAsync(fixture)).Count(p => p.Key == keys[4]), "it waits");
    }
}
