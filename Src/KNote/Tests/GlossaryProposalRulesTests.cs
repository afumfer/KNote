using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>
/// The terms proposed for the glossary (KNote Atlas, stage 5, K21-K23) without the AI: what is taken of its answer, what waits, and the
/// glossary with a row or a variant more (GlossaryTable.Append and AddVariant), with nothing of what people wrote changed.
/// </summary>
[TestClass]
public class GlossaryProposalRulesTests
{
    private static readonly List<PeriodNoteDto> Notes = new()
    {
        new() { NoteId = Guid.NewGuid(), NoteNumber = 12, Topic = "QL storage", Text = "The QL had two Microdrives. A micro-drive is slow, says PCML." },
        new() { NoteId = Guid.NewGuid(), NoteNumber = 13, Topic = "QDOS", Text = "QDOS was written by Tony Tebby." }
    };

    private static readonly HashSet<string> None = new();

    private static List<GlossaryTermDto> Terms(string glossary) => GlossaryTable.Parse(glossary).Terms;

    [TestMethod]
    public void Read_TheTermsWithTheirMeaning_VariantsAndNotes()
    {
        var read = GlossaryProposalRules.Read(
            "- **Microdrives** | Tape units of the QL. | micro-drive, MDV, none | (#12)\n* QDOS: the operating system of the QL (#13, #12).\n", Notes, None);

        Assert.AreEqual(2, read.Count);
        Assert.AreEqual(("microdrives", "Microdrives", "Tape units of the QL."), (read[0].Key, read[0].Term, read[0].Meaning));
        CollectionAssert.AreEqual(new[] { "micro-drive" }, read[0].AlsoWrittenAs, "MDV is in no note");
        Assert.AreEqual((12, Notes[0].NoteId, "QL storage"), (read[0].Notes.Single().NoteNumber, read[0].Notes.Single().NoteId, read[0].Notes.Single().Topic));
        Assert.AreEqual(("QDOS", "the operating system of the QL."), (read[1].Term, read[1].Meaning));
        CollectionAssert.AreEqual(new[] { 13 }, read[1].Notes.Select(n => n.NoteNumber).ToList(), "#12 doesn't write it");
    }

    [TestMethod]
    [DataRow("- QDOS | The operating system of the QL | | (#99)", "a note not read")]
    [DataRow("- QDOS | The operating system of the QL | |", "no note")]
    [DataRow("- QDOS | The operating system of the QL | | (#12)", "a note that doesn't write it")]
    [DataRow("- Minerva | Another operating system | | (#13)", "invented")]
    [DataRow("- QDOS | | | (#13)", "without a meaning")]
    [DataRow("- QDOS | QDOS | | (#13)", "no meaning at all")]
    [DataRow("- Q | Part of a word | | (#13)", "only as a whole word")]
    [DataRow("None.", "nothing")]
    [DataRow("| Term | Meaning | Also written as |\n|---|---|---|", "the header of a table")]
    public void Read_LeavesOut(string answer, string why) => Assert.IsEmpty(GlossaryProposalRules.Read(answer, Notes, None), why);

    [TestMethod]
    public void Read_NotTheOnesKnown_EachOneOnce_AndFiveAtMost()
    {
        var known = GlossaryProposalRules.Forms(new[] { new GlossaryTermDto { Term = "Microdrive", AlsoWrittenAs = { "MICRODRIVES" } } });
        Assert.IsEmpty(GlossaryProposalRules.Read("- Microdrives | Tape units | | (#12)", Notes, known), "a variant of the glossary");

        var variant = GlossaryProposalRules.Read("- micro-drive | A tape unit | Microdrives, PCML | (#12)", Notes, known).Single();
        CollectionAssert.AreEqual(new[] { "PCML" }, variant.AlsoWrittenAs, "nor its variants");

        var many = new List<PeriodNoteDto> { new() { NoteNumber = 1, Text = "T1x T2x T3x T4x T5x T6x" } };
        var lines = string.Join("\n", new[] { 1, 1, 2, 3, 4, 5, 6 }.Select(i => $"- T{i}x | meaning {i} | | (#1)"));
        CollectionAssert.AreEqual(new[] { "T1x", "T2x", "T3x", "T4x", "T5x" }, GlossaryProposalRules.Read(lines, many, None).Select(p => p.Term).ToList());
    }

    [TestMethod]
    public void Add_TheSameTermJoinsItsNotes_NotTheDismissedNorTheOnesOfTheGlossary_WithALimit()
    {
        static GlossaryProposalDto New(string term, string meaning = "m") => new()
        {
            Key = GlossaryProposalRules.Key(term), Term = term, Meaning = meaning, Notes = { new AtlasNoteRefDto { NoteId = Guid.NewGuid() } }
        };
        var stored = new GlossaryProposalsDto { Dismissed = { new GlossaryDismissedTermDto { Key = "dismissed", Term = "Dismissed" } } };

        Assert.AreEqual(1, GlossaryProposalRules.Add(stored, new[] { New("QDOS", "first"), New("Dismissed"), New("Known") }, new HashSet<string> { "known" }));
        Assert.AreEqual(0, GlossaryProposalRules.Add(stored, new[] { New("qdos", "second") }, None));
        var waiting = stored.Proposals.Single();
        Assert.AreEqual(("QDOS", "first", 2), (waiting.Term, waiting.Meaning, waiting.Notes.Count));

        GlossaryProposalRules.Add(stored, Enumerable.Range(1, 60).Select(i => New($"Term {i}")), None);
        Assert.AreEqual(GlossaryProposalRules.MaxWaiting, stored.Proposals.Count);
        Assert.AreEqual(1, GlossaryProposalRules.Add(stored, new[] { New("Later") }, new HashSet<string> { "qdos" }), "one in the glossary now leaves room");
    }

    [TestMethod]
    public void Remove_Dismissed_ButAPersonCanProposeItAgain()
    {
        var stored = new GlossaryProposalsDto { Proposals = { new GlossaryProposalDto { Key = "ql", Term = "QL" } } };

        Assert.IsTrue(GlossaryProposalRules.Remove(stored, "ql", dismiss: true, new DateTime(2026, 12, 16)));
        Assert.IsFalse(GlossaryProposalRules.Remove(stored, "ql", dismiss: true, new DateTime(2026, 12, 16)));
        Assert.AreEqual("QL", stored.Dismissed.Single().Term);

        GlossaryProposalRules.AddVariant(stored, new GlossaryProposalDto { Key = "ql", Term = "QL", VariantOf = "Sinclair QL" });
        Assert.AreEqual((1, 0), (stored.Proposals.Count, stored.Dismissed.Count));
    }

    [TestMethod]
    public void KnownIn_OnlyTheOnesTheTextsWrite()
    {
        var stored = new GlossaryProposalsDto
        {
            Proposals = { new GlossaryProposalDto { Term = "QDOS" } }, Dismissed = { new GlossaryDismissedTermDto { Term = "PCML" }, new GlossaryDismissedTermDto { Term = "Psion" } }
        };
        CollectionAssert.AreEqual(new[] { "QL", "QDOS", "PCML" },
            GlossaryProposalRules.KnownIn(Notes.Select(n => n.Text), new[] { new GlossaryTermDto { Term = "QL" }, new GlossaryTermDto { Term = "CPC" } }, stored));
    }

    [TestMethod]
    public void TheRequest_AsksForThem_OnlyWithTheTermsKnown()
    {
        var with = KnowledgeWritingRules.FinalRequest("QL", null!, 600, 1, ["x"], "", "Spanish", knownTerms: ["QL", "SMSQ/E"]);
        StringAssert.Contains(with, "in six parts");
        StringAssert.Contains(with, "4. «## Glossary terms»");
        StringAssert.Contains(with, "already known: QL, SMSQ/E.");
        StringAssert.Contains(with, "6. «## Facts»", "the facts, the last ones");
        StringAssert.EndsWith(with, "Write it in Spanish.");
        var without = KnowledgeWritingRules.FinalRequest("QL", null!, 600, 1, ["x"], "", "");
        StringAssert.Contains(without, "in five parts");
        StringAssert.Contains(without, "5. «## Facts»");
        Assert.IsFalse(without.Contains("Glossary terms"));
        StringAssert.Contains(KnowledgeWritingRules.UpdateRequest("QL", null!, 600, new KnowledgeCardUpdateDto(), 1, ["x"], "", "", knownTerms: []), "6. «## Facts»");

        var parts = KnowledgeWritingRules.Split("The QL.\n\n## Contradictions\n\nNone.\n\n## Glossary terms\n\n- QDOS | Its system | | (#13)");
        Assert.AreEqual(("The QL.", "", "- QDOS | Its system | | (#13)"), (parts.CurrentState, parts.Contradictions, parts.GlossaryTerms));
    }

    [TestMethod]
    public void TermError_WhatCantBeATerm()
    {
        Assert.IsNull(GlossaryProposalRules.TermError("SMSQ/E"));
        foreach (var wrong in new[] { null, " ", "1984", "QL, Sinclair", new string('x', 61), "one two three four five six seven" })
            Assert.IsNotNull(GlossaryProposalRules.TermError(wrong!), wrong);
    }

    #region The glossary

    private const string Glossary = "<!-- Help -->\r\n\r\n| Term | Meaning | Also written as |\r\n|---|---|---|\r\n|QL|A computer|ql|\r\n| SMSQ/E | A system | SMSQE |";

    [TestMethod]
    public void Append_AfterTheLastRow_TheRestAsItIs()
    {
        var text = GlossaryTable.Append(Glossary + "\r\n\r\nNotes of a person | with a pipe.\r\n",
            new GlossaryTermDto { Term = "A|B", Meaning = "Two\nlines", AlsoWrittenAs = { "ab", "QL", "a b" } });

        Assert.AreEqual(Glossary + "\r\n| A\\|B | Two lines | ab, a b |\r\n\r\nNotes of a person | with a pipe.\r\n", text, "QL is another term");
        var term = Terms(text).Last();
        Assert.AreEqual(("A|B", 3), (term.Term, term.Row));
        Assert.AreEqual(0, GlossaryTable.Parse(text).Issues.Count);
    }

    [TestMethod]
    public void Append_ATermThatIsThere_AlsoAsAVariant_IsNot()
    {
        Assert.IsNull(GlossaryTable.Append(Glossary, new GlossaryTermDto { Term = "ql", Meaning = "x" }));
        Assert.IsNull(GlossaryTable.Append(Glossary, new GlossaryTermDto { Term = "smsqe", Meaning = "x" }));
        Assert.IsTrue(GlossaryTable.Has(Glossary, "Smsqé"));
        Assert.IsFalse(GlossaryTable.Has(Glossary, "A computer"), "a meaning is not a term");
    }

    [TestMethod]
    [DataRow("", "no note text")]
    [DataRow("Only words.", "without a table")]
    [DataRow("Text\n\n| Term | Meaning |\n|---|---|\n| QL | A computer |", "two columns, at the end")]
    [DataRow("| Term | Meaning | Also written as |", "only its header")]
    [DataRow("| Term | Meaning | Also written as |\r\n|---|---|---|\r\n", "empty")]
    [DataRow("| Term | Meaning | Also written as |\n|:--|:-:|---|\n| | | |\n\nMore", "with an empty row")]
    public void Append_WithAnyTable_TheTermIsRead(string glossary, string why)
    {
        var before = Terms(glossary).Select(t => t.Term).ToList();

        var text = GlossaryTable.Append(glossary, new GlossaryTermDto { Term = "QDOS", Meaning = "Its system", AlsoWrittenAs = { "Q-DOS" } });
        text = GlossaryTable.Append(text, new GlossaryTermDto { Term = "Minerva", Meaning = "Another one" });

        var after = Terms(text);
        CollectionAssert.AreEqual(before.Concat(new[] { "QDOS", "Minerva" }).ToList(), after.Select(t => t.Term).ToList(), why);
        CollectionAssert.AreEqual(new[] { "Q-DOS" }, after.Single(t => t.Term == "QDOS").AlsoWrittenAs);
        foreach (var line in glossary.Split('\n').Select(l => l.Trim('\r')))
            StringAssert.Contains(text, line);
        StringAssert.Contains(text, "---", "with its separator");
        Assert.AreEqual(text.Contains("\r\n"), !text.Replace("\r\n", "").Contains('\n'), "its line ends");
    }

    [TestMethod]
    [DataRow("| QL | A computer | ql |", "| QL | A computer | ql, Sinclair QL |")]
    [DataRow("|QL|A computer|ql|", "|QL|A computer| ql, Sinclair QL |")]
    [DataRow("| QL | A computer | |", "| QL | A computer | Sinclair QL |")]
    [DataRow("| QL | A computer |", "| QL | A computer | Sinclair QL |")]
    [DataRow("| QL | A computer", "| QL | A computer | Sinclair QL |")]
    [DataRow("| QL | A computer | ql", "| QL | A computer | ql, Sinclair QL |")]
    [DataRow("| QL | A \\| computer | ql | more |", "| QL | A \\| computer | ql, Sinclair QL | more |")]
    public void AddVariant_OnlyItsCellChanges(string row, string expected)
    {
        var before = "Text\r\n| Term | Meaning | Also written as |\r\n|---|---|---|\r\n" + row + "\r\n| CPC | Another | |\r\n";

        var text = GlossaryTable.AddVariant(before, "ql", "Sinclair QL");

        Assert.AreEqual(before.Replace(row + "\r\n", expected + "\r\n"), text);
        Assert.AreEqual("Sinclair QL", Terms(text)[0].AlsoWrittenAs.Last());
        Assert.AreEqual(text, GlossaryTable.AddVariant(text, "SINCLAIR QL", "sinclair ql"), "there already");
        Assert.IsNull(GlossaryTable.AddVariant(text, "Psion", "x"), "no row of that term");
    }

    #endregion
}
