using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>The filter of the lists of conversations (the AI sessions and the chat room threads), common to both apps.</summary>
[TestClass]
public class ConversationFilterRulesTests
{
    private static AiChatSessionInfoDto Session(int number, string topic) => new() { NoteId = Guid.NewGuid(), NoteNumber = number, Topic = topic };

    private static readonly List<AiChatSessionInfoDto> Sessions = new()
    {
        Session(12, "Cómo agrupar un grid de Radzen"),
        Session(123, "Radzen: migración"),
        Session(7, "Compare #12 with the other one"),
        Session(8, null)
    };

    [TestMethod]
    [DataRow("", "12,123,7,8")]
    [DataRow("   ", "12,123,7,8")]
    [DataRow("radzen", "12,123")]
    [DataRow("  RADZEN   como ", "12")]
    [DataRow("migracion", "123")]
    [DataRow("grid migración", "")]
    [DataRow("#12", "12,7")]
    [DataRow("#123", "123")]
    [DataRow("#12 grid", "12")]
    [DataRow("#", "7")]
    [DataRow("12", "7")]
    [DataRow("#0", "")]
    public void ByTopic_AllTheWords_InAnyOrder_WithoutCaseNorAccents_AndByNumber(string filter, string expected) =>
        Assert.AreEqual(expected, string.Join(",", ConversationFilterRules.Apply(Sessions, filter).Select(s => s.NoteNumber)));

    [TestMethod]
    public void TheOnesFoundInTheMessages_AreShownToo_InTheOrderOfTheList()
    {
        var shown = ConversationFilterRules.Apply(Sessions, "grid", new[] { Sessions[3].NoteId, Sessions[1].NoteId });

        CollectionAssert.AreEqual(new[] { 12, 123, 8 }, shown.Select(s => s.NoteNumber).ToList());
    }

    [TestMethod]
    public void EachWord_CanBeInADifferentText()
    {
        var words = ConversationFilterRules.Words("Radzen FRIDAY #5");

        Assert.IsTrue(ConversationFilterRules.Matches(words, 5, "Radzen", new[] { null, "On friday" }));
        Assert.IsTrue(ConversationFilterRules.Matches(words, 6, "Radzen", new[] { "On friday, see #5." }));
        Assert.IsFalse(ConversationFilterRules.Matches(words, 6, "Radzen", new[] { "On friday, see #55" }));
        Assert.IsFalse(ConversationFilterRules.Matches(words, 5, "Radzen"));
    }

    [TestMethod]
    [DataRow("a migración", "migracion")]
    [DataRow("array[0]", "array")]
    [DataRow("snake_casing", "casing")]
    [DataRow("#12345 grid", "grid")]
    [DataRow("#123", "123")]
    [DataRow("% _", null)]
    public void TheRepository_LooksFirstForTheLongestRunOfLettersAndDigits(string filter, string expected) =>
        Assert.AreEqual(expected, ConversationFilterRules.RepositoryText(ConversationFilterRules.Words(filter)));

    [TestMethod]
    public void OfASession_OnlyWhatIsShownIsRead()
    {
        var turns = new[]
        {
            new AiChatTurnDto { Prompt = "Question", Answer = "Answer", Attachments = { new AiChatAttachmentDto { FileName = "plan.pdf" } } },
            new AiChatTurnDto { Prompt = "Sent by the app", Answer = "Next", Automatic = true, Actions = { new AiActionDto { Text = "Note created" } } }
        };

        var texts = string.Join("|", ConversationFilterRules.TextsOf(turns));

        StringAssert.StartsWith(texts, "Question|Answer|plan.pdf|Next|");
        StringAssert.Contains(texts, "Note created");
    }

    [TestMethod]
    public void OfAThread_WhoWritesAndTheMessages_WithoutTheAddressOfTheImages()
    {
        var messages = new[] { new ChatRoomMessageDto { UserName = "jdoe", Text = "See ![the plan](Container/x.png) and [this](https://knote.net)" } };

        CollectionAssert.AreEqual(new[] { "jdoe", "See the plan and [this](https://knote.net)" }, ConversationFilterRules.TextsOf(messages).ToList());
    }

    [TestMethod]
    public void TheTitleOfAList()
    {
        Assert.AreEqual("Sessions", ConversationFilterRules.Title("Sessions", 0, 0, "x"));
        Assert.AreEqual("Sessions (120)", ConversationFilterRules.Title("Sessions", 120, 120, " "));
        Assert.AreEqual("Sessions (3 of 120)", ConversationFilterRules.Title("Sessions", 3, 120, "radzen"));
    }
}
