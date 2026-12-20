using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Tests;

/// <summary>The filter a user has on a list of conversations: when it searches in the messages, and which answer counts.</summary>
[TestClass]
public class ConversationFilterTests
{
    private static readonly AiChatSessionInfoDto Grid = new() { NoteId = Guid.NewGuid(), NoteNumber = 1, Topic = "A grid" };
    private static readonly AiChatSessionInfoDto Mail = new() { NoteId = Guid.NewGuid(), NoteNumber = 2, Topic = "A mail" };
    private static readonly AiChatSessionInfoDto[] Sessions = { Grid, Mail };

    private readonly List<string> _searched = new();
    private Func<string, Task<Result<List<Guid>>>> _find = _ => Task.FromResult(Found());
    private ConversationFilter _filter = null!;

    [TestInitialize]
    public void Initialize() => _filter = new ConversationFilter(text =>
    {
        _searched.Add(text);
        return _find(text);
    }) { Pause = TimeSpan.Zero };

    private static Result<List<Guid>> Found(params AiChatSessionInfoDto[] sessions) => new() { Entity = sessions.Select(s => s.NoteId).ToList() };

    private static Result<List<Guid>> Failed(string error)
    {
        var result = new Result<List<Guid>>();
        result.AddErrorMessage(error);
        return result;
    }

    private List<AiChatSessionInfoDto> Shown => _filter.Apply(Sessions);

    [TestMethod]
    public async Task OnlyTheTopics_UntilTheMessagesAreAskedFor()
    {
        await _filter.SetAsync("grid", false);

        CollectionAssert.AreEqual(new[] { Grid }, Shown);
        Assert.AreEqual(0, _searched.Count);

        _find = _ => Task.FromResult(Found(Mail));
        await _filter.SetAsync("grid", true);

        CollectionAssert.AreEqual(Sessions, Shown, "the topics and the messages");
        CollectionAssert.AreEqual(new[] { "grid" }, _searched);

        await _filter.SetAsync("grid", false);
        CollectionAssert.AreEqual(new[] { Grid }, Shown);
    }

    [TestMethod]
    public async Task WhileTheUserWrites_OnlyTheLastTextIsSearched()
    {
        _filter.Pause = TimeSpan.FromMilliseconds(50);

        await Task.WhenAll(_filter.SetAsync("m", true), _filter.SetAsync("ma", true), _filter.SetAsync("mai", true));

        CollectionAssert.AreEqual(new[] { "mai" }, _searched);
    }

    [TestMethod]
    public async Task TheAnswerOfAnOlderSearch_IsIgnored()
    {
        var first = new TaskCompletionSource<Result<List<Guid>>>();
        var second = new TaskCompletionSource<Result<List<Guid>>>();
        _find = text => text == "one" ? first.Task : second.Task;
        var one = _filter.SetAsync("one", true);
        while (_searched.Count == 0)
            await Task.Delay(1);
        var two = _filter.SetAsync("two", true);

        second.SetResult(Found(Mail));
        await two;
        first.SetResult(Found(Grid));
        await one;

        CollectionAssert.AreEqual(new[] { Mail }, Shown);
        Assert.IsFalse(_filter.Searching);
    }

    [TestMethod]
    public async Task TheListIsShownAtOnce_AndAgainWithWhatIsFound()
    {
        var seen = new List<(bool Searching, int Shown)>();
        _find = _ => Task.FromResult(Found(Mail));
        _filter.Changed += () => seen.Add((_filter.Searching, Shown.Count));

        await _filter.SetAsync("grid", true);

        CollectionAssert.AreEqual(new[] { (true, 1), (false, 2) }, seen);
    }

    [TestMethod]
    public async Task SpacesAndCase_AreNotAnotherSearch()
    {
        _find = _ => Task.FromResult(Found(Mail));
        await _filter.SetAsync("word", true);

        await _filter.SetAsync("Word ", true);

        Assert.AreEqual(1, _searched.Count);
        Assert.AreEqual("Word ", _filter.Text);
        CollectionAssert.AreEqual(new[] { Mail }, Shown);
    }

    [TestMethod]
    public async Task WhenTheMessagesCantBeSearched_TheTopicsAreFiltered_AndTheReasonIsSaid()
    {
        _find = _ => Task.FromResult(Failed("no server"));
        await _filter.SetAsync("grid", true);

        CollectionAssert.AreEqual(new[] { Grid }, Shown);
        Assert.AreEqual("Only the titles are filtered: no server", _filter.Notice);

        _find = _ => throw new InvalidOperationException("broken");
        await _filter.SetAsync("mail", true);
        StringAssert.Contains(_filter.Notice, "broken");
        Assert.IsFalse(_filter.Searching);

        _filter.Clear();
        Assert.IsNull(_filter.Notice);
        CollectionAssert.AreEqual(Sessions, Shown);
    }

    [TestMethod]
    public async Task Refresh_SearchesAgain_KeepingWhatWasFound()
    {
        await _filter.RefreshAsync();
        await _filter.SetAsync("word", false);
        await _filter.RefreshAsync();
        Assert.AreEqual(0, _searched.Count, "nothing to search in the messages");

        _find = _ => Task.FromResult(Found(Mail));
        await _filter.SetAsync("word", true);
        _find = _ => Task.FromResult(Failed("no server"));
        await _filter.RefreshAsync();
        CollectionAssert.AreEqual(new[] { Mail }, Shown, "the last good answer");

        _find = _ => Task.FromResult(Found(Grid));
        await _filter.RefreshAsync();
        CollectionAssert.AreEqual(new[] { Grid }, Shown);
        Assert.AreEqual(3, _searched.Count);
    }
}
