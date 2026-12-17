using KNote.Model.Core;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>GlossaryProposalSectionRules: «Proposed terms» of the glossary in both apps (KNote Atlas, stage 5, 5.6b).</summary>
[TestClass]
public class GlossaryProposalSectionRulesTests
{
    private static AtlasNoteRefDto Note(int number, string topic) => new() { NoteId = Guid.NewGuid(), NoteNumber = number, Topic = topic };

    private static GlossaryProposalDto Term(string term = "QLUB") => new()
    {
        Key = GlossaryProposalRules.Key(term), Term = term, Meaning = "Board with emulators", AlsoWrittenAs = ["QL USB", "QL-USB"],
        Notes = [Note(70, "a"), Note(71, "b"), Note(72, "c"), Note(156, "d")], Card = Note(873, "QLNET")
    };

    private static GlossaryProposalDto Variant(bool needsMeaning) => new()
    {
        Key = "motorola 68008", Term = "Motorola 68008", VariantOf = "Motorola", NeedsMeaning = needsMeaning, ProposedBy = "armando", Card = Note(900, "Motorola")
    };

    [TestMethod]
    public void HowAProposalIsShown()
    {
        Assert.AreEqual("Proposed terms", GlossaryProposalSectionRules.TitleWith([]));
        Assert.AreEqual("Proposed terms (1)", GlossaryProposalSectionRules.TitleWith([Term()]));
        Assert.AreEqual("Board with emulators", GlossaryProposalSectionRules.What(Term()));
        Assert.AreEqual("QL USB, QL-USB", GlossaryProposalSectionRules.Others(Term()));
        Assert.AreEqual("Card «QLNET» · #70, #71, #72, #156", GlossaryProposalSectionRules.From(Term()));
        Assert.AreEqual("Another way of writing «Motorola»", GlossaryProposalSectionRules.What(Variant(false)));
        StringAssert.EndsWith(GlossaryProposalSectionRules.What(Variant(true)), "it needs a meaning");
        Assert.AreEqual("Card «Motorola» · armando", GlossaryProposalSectionRules.From(Variant(true)));
        CollectionAssert.AreEqual(new[] { "#70 a", "#71 b", "#72 c", "#873 QLNET" },
            GlossaryProposalSectionRules.Samples(Term()).Select(GlossaryProposalSectionRules.Sample).ToList());
    }

    [TestMethod]
    public void Request_OfATerm_AsItWasLeft()
    {
        var proposal = Term();
        Assert.AreEqual(new GlossaryTermInput("QLUB", "Board with emulators", "QL USB, QL-USB"), GlossaryProposalSectionRules.Input(proposal));

        var request = GlossaryProposalSectionRules.Request(proposal, new GlossaryTermInput(" QLUB ", "A board\r\nwith USB", "QL USB, "), out var error);

        Assert.IsNull(error);
        Assert.AreEqual(("qlub", "QLUB", "A board with USB", "QL USB"), (request.Key, request.Term, request.Meaning, string.Join("|", request.AlsoWrittenAs)));
    }

    [TestMethod]
    public void Request_WhatIsMissingOrWrong_IsSaid()
    {
        string? Error(GlossaryProposalDto proposal, string term, string meaning, string others = "")
        {
            var request = GlossaryProposalSectionRules.Request(proposal, new GlossaryTermInput(term, meaning, others), out var error);
            Assert.AreEqual(error == null, request != null);
            return error;
        }

        Assert.AreEqual("The term is required.", Error(Term(), " ", "x"));
        Assert.AreEqual("«QLUB» needs a meaning to be added to the glossary.", Error(Term(), "QLUB", " "));
        StringAssert.StartsWith(Error(Term(), "QLUB", "x", "QL, one two three four five six seven"), "«one two three four five six seven» can't be another way of writing it.");
        Assert.AreEqual("«Motorola» needs a meaning to be added to the glossary.", Error(Variant(true), "Motorola 68008", ""));
        Assert.IsNull(Error(Variant(false), "Motorola 68008", ""), "its term is there: only the name");
    }

    [TestMethod]
    public void Request_OfAnotherName_WithoutWhatIsNotAsked()
    {
        var request = GlossaryProposalSectionRules.Request(Variant(false), new GlossaryTermInput("M68008", "not asked", "not asked"), out _);
        Assert.AreEqual(("M68008", null, null), (request.Term, request.Meaning, request.AlsoWrittenAs));
    }

    [TestMethod]
    public void Next_TheSameOne_OrTheOneThatTookItsPlace()
    {
        var (a, b, c) = (Term("A1"), Term("B1"), Term("C1"));
        Assert.AreSame(b, GlossaryProposalSectionRules.Next([a, b, c], Term("B1"), 1));
        Assert.AreSame(c, GlossaryProposalSectionRules.Next([a, c], b, 1));
        Assert.AreSame(b, GlossaryProposalSectionRules.Next([a, b], c, 2));
        Assert.IsNull(GlossaryProposalSectionRules.Next([], a, 0));
        Assert.IsNull(GlossaryProposalSectionRules.Next([a], null!, -1));
    }
}
