using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// The block «Candidates» of the section «Knowledge base» and «Propose as knowledge card» (KnowledgeCandidateSectionRules, 5.5b).
/// </summary>
[TestClass]
public class KnowledgeCandidateSectionRulesTests
{
    private static KnowledgeCandidateDto Candidate(EnumKnowledgeCandidateSource source = EnumKnowledgeCandidateSource.Name, int notes = 9, int start = 9) => new()
    {
        Key = "motorola", Name = "Motorola", Source = source, Notes = notes, Folders = 3,
        NoteIds = Enumerable.Range(0, start).Select(_ => Guid.NewGuid()).ToList(),
        Samples = [new() { NoteNumber = 12, Topic = "Motorola\r\n68000" }, new() { NoteNumber = 15, Topic = "QL" }]
    };

    [TestMethod]
    public void Summary_HowMany_AndWhenTheNotesWereRead()
    {
        var detected = new DateTime(2026, 12, 15, 9, 30, 0);
        Assert.AreEqual("", KnowledgeCandidateSectionRules.Summary(null));
        Assert.AreEqual(KnowledgeCandidateSectionRules.NeverDetected, KnowledgeCandidateSectionRules.Summary(new KnowledgeCandidatesDto()));
        StringAssert.StartsWith(KnowledgeCandidateSectionRules.Summary(new KnowledgeCandidatesDto { DetectedDate = detected, NotesRead = 683 }),
            KnowledgeCandidateSectionRules.None);
        Assert.AreEqual("1 candidate · last search 2026-12-15 09:30, 683 notes read",
            KnowledgeCandidateSectionRules.Summary(new KnowledgeCandidatesDto { DetectedDate = detected, NotesRead = 683, Candidates = [Candidate()] }));
        // Proposed by a person before the job read the notes for the first time.
        Assert.AreEqual($"2 candidates · {KnowledgeCandidateSectionRules.NeverDetected}",
            KnowledgeCandidateSectionRules.Summary(new KnowledgeCandidatesDto { Candidates = [Candidate(), Candidate()] }));
    }

    [TestMethod]
    public void EachCandidate_WhereItComesFrom_AndItsExamplesInOneLine()
    {
        var proposed = Candidate(EnumKnowledgeCandidateSource.Extraction);
        proposed.ExtractionNoteNumber = 864;
        Assert.AreEqual("Extraction #864", KnowledgeCandidateSectionRules.From(proposed));
        proposed.ProposedBy = "ana";
        Assert.AreEqual("Extraction #864 (ana)", KnowledgeCandidateSectionRules.From(proposed));
        Assert.AreEqual("Glossary", KnowledgeCandidateSectionRules.From(Candidate(EnumKnowledgeCandidateSource.Glossary)));
        var fromAssistant = Candidate(EnumKnowledgeCandidateSource.Assistant);
        Assert.AreEqual("From the assistant", KnowledgeCandidateSectionRules.From(fromAssistant));
        fromAssistant.ProposedBy = "ana";
        Assert.AreEqual("From the assistant (ana)", KnowledgeCandidateSectionRules.From(fromAssistant));
        Assert.AreEqual("Repeated name", KnowledgeCandidateSectionRules.From(Candidate()));
        Assert.AreEqual("Similar notes", KnowledgeCandidateSectionRules.From(Candidate(EnumKnowledgeCandidateSource.Similar)));
        Assert.AreEqual("#12 Motorola 68000 · #15 QL", KnowledgeCandidateSectionRules.Examples(Candidate()));
        Assert.AreEqual("", KnowledgeCandidateSectionRules.Examples(null));
    }

    [TestMethod]
    public void TheNotesItStartsFrom_AllOrSome()
    {
        StringAssert.StartsWith(KnowledgeCandidateSectionRules.StartNotesText(Candidate()), "It starts from its 9 notes.");
        StringAssert.StartsWith(KnowledgeCandidateSectionRules.StartNotesText(Candidate(notes: 1, start: 1)), "It starts from its note.");
        StringAssert.StartsWith(KnowledgeCandidateSectionRules.StartNotesText(Candidate(notes: 45, start: 20)), "It starts from 20 of its 45 notes.");
        StringAssert.StartsWith(KnowledgeCandidateSectionRules.StartNotesText(Candidate(notes: 0, start: 0)), "It has no notes to start from");
    }

    [TestMethod]
    public void Accept_ItsKey_WithTheNameAndTheClassesWritten_OrWhyNot()
    {
        var accepted = KnowledgeCandidateSectionRules.AcceptRequest(Candidate(), " Motorola  Inc ", ["Company"], "CPU, company", [], out var error);

        Assert.IsNull(error);
        Assert.AreEqual(("motorola", "Motorola Inc"), (accepted.Key, accepted.Name));
        CollectionAssert.AreEqual(new[] { "Company", "CPU" }, accepted.Classes);
        Assert.IsNull(KnowledgeCandidateSectionRules.AcceptRequest(Candidate(), " ", [], "", [], out error));
        Assert.IsNotNull(error);
        Assert.IsNull(KnowledgeCandidateSectionRules.AcceptRequest(Candidate(), "INTEL", [], "", [new() { Name = "Intel", NoteNumber = 5 }], out error));
        StringAssert.Contains(error, "#5");
    }

    [TestMethod]
    public void TheSameCandidate_InAListReadAgain()
    {
        var read = Candidate();
        Assert.AreSame(read, KnowledgeCandidateSectionRules.Same([read], Candidate()));
        Assert.IsNull(KnowledgeCandidateSectionRules.Same([], Candidate()));
        Assert.IsNull(KnowledgeCandidateSectionRules.Same([read], null));
    }

    [TestMethod]
    public void Propose_AnExtractionWithItsHeader_WithItsFirstConcept()
    {
        var extraction = new SavedExtractionDto { Topic = "The history of the Sinclair QL" };
        Assert.IsFalse(KnowledgeCandidateSectionRules.CanPropose(null));
        Assert.IsFalse(KnowledgeCandidateSectionRules.CanPropose(extraction), "without its header");

        extraction.Header = new ExtractionHeaderDto();
        Assert.IsTrue(KnowledgeCandidateSectionRules.CanPropose(extraction));
        Assert.AreEqual("The history of the Sinclair QL", KnowledgeCandidateSectionRules.ProposedName(extraction), "without concepts, its topic");
        extraction.Header.Concepts = [new() { Name = " " }, new() { Name = "Sinclair  QL" }, new() { Name = "QDOS" }];
        Assert.AreEqual("Sinclair QL", KnowledgeCandidateSectionRules.ProposedName(extraction));
        extraction.Header.Concepts = [new() { Name = new string('a', KnowledgeRules.MaxNameLength + 20) }];
        Assert.AreEqual(KnowledgeRules.MaxNameLength, KnowledgeCandidateSectionRules.ProposedName(extraction).Length);
    }
}
