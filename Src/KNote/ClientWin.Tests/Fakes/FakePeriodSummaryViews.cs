using KNote.ClientWin.Core;
using KNote.Model;
using KNote.Model.Dto;

namespace KNote.ClientWin.Tests.Fakes;

/// <summary>IViewPeriodSummary test double (RepositoryPeriodSummaryCtrl): keeps every message shown and counts the refreshes.</summary>
internal class FakePeriodSummaryView : IViewPeriodSummary
{
    public List<string> ShownInfo { get; } = new();
    public int RefreshViewCount { get; private set; }

    public void ShowView() { }
    public Result<EControllerResult> ShowModalView() => new(EControllerResult.Executed);
    public void RefreshView() => RefreshViewCount++;
    public void OnClosingView() { }

    public virtual DialogResult ShowInfo(string info, string caption = "KNote", MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.Information)
    {
        ShownInfo.Add(info);
        return DialogResult.OK;
    }

    public Control PanelView() => throw new NotSupportedException($"{nameof(PanelView)} not configured for this test");
    public void ConfigureEmbededMode() { }
    public void ConfigureWindowMode() { }
}

/// <summary>IViewReviewSelection test double (ReviewSelectionCtrl): keeps every message shown.</summary>
internal class FakeReviewSelectionView : IViewReviewSelection
{
    public List<string> ShownInfo { get; } = new();

    public void ShowView() { }
    public Result<EControllerResult> ShowModalView() => new(EControllerResult.Executed);
    public void RefreshView() { }
    public void OnClosingView() { }

    public DialogResult ShowInfo(string info, string caption = "KNote", MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.Information)
    {
        ShownInfo.Add(info);
        return DialogResult.OK;
    }
}

/// <summary>IViewExtraction test double (RepositoryExtractionCtrl): keeps every message shown and counts the refreshes.</summary>
internal class FakeExtractionView : IViewExtraction
{
    public List<string> ShownInfo { get; } = new();
    public int RefreshViewCount { get; private set; }
    public List<(string Question, bool CancelByDefault)> Asked { get; } = new();
    public bool Answer { get; set; } = true;

    public void ShowView() { }
    public Result<EControllerResult> ShowModalView() => new(EControllerResult.Executed);
    public void RefreshView() => RefreshViewCount++;
    public void OnClosingView() { }

    public DialogResult ShowInfo(string info, string caption = "KNote", MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.Information)
    {
        ShownInfo.Add(info);
        return DialogResult.OK;
    }

    public bool Confirm(string question, string caption, bool cancelByDefault)
    {
        Asked.Add((question, cancelByDefault));
        return Answer;
    }

    // «Propose as knowledge card…» (5.5b): the names given (then null: cancelled), and the previous name of each time it was asked.
    public Queue<string?> CardNames { get; } = new();
    public List<string?> CardNamePrevious { get; } = new();

    public string AskCardName(SavedExtractionDto extraction, IReadOnlyList<KnowledgeCardInfoDto> cards, string previousName)
    {
        CardNamePrevious.Add(previousName);
        return CardNames.Count > 0 ? CardNames.Dequeue()! : null!;
    }

    // «Add to a card…» (5.5c): the card given (null: cancelled), and what it was asked with.
    public Guid? CardToAdd { get; set; }
    public bool ProposeVariant { get; set; }
    public List<KnowledgeAddToCardInput> CardToAddAsked { get; } = new();

    public KnowledgeAddToCardChoice AskCardToAdd(KnowledgeAddToCardInput input)
    {
        CardToAddAsked.Add(input);
        return CardToAdd is Guid id ? new KnowledgeAddToCardChoice(id, ProposeVariant) : null!;
    }

    public Control PanelView() => throw new NotSupportedException($"{nameof(PanelView)} not configured for this test");
    public void ConfigureEmbededMode() { }
    public void ConfigureWindowMode() { }
}

/// <summary>IViewReviewSources test double (ReviewSourcesCtrl).</summary>
internal class FakeReviewSourcesView : IViewReviewSources
{
    public void ShowView() { }
    public Result<EControllerResult> ShowModalView() => new(EControllerResult.Executed);
    public void RefreshView() { }
    public void OnClosingView() { }

    public DialogResult ShowInfo(string info, string caption = "KNote", MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.Information) =>
        DialogResult.OK;
}

/// <summary>IViewKnowledge test double (RepositoryKnowledgeCtrl): keeps what it was asked and gives the answers of «New card…» in order.</summary>
internal class FakeKnowledgeView : IViewKnowledge
{
    public List<string> ShownInfo { get; } = new();
    public int RefreshViewCount { get; private set; }
    public List<(string Question, string Caption, bool CancelByDefault)> Asked { get; } = new();
    public bool Answer { get; set; } = true;
    public Queue<KnowledgeNewCardInput?> NewCards { get; } = new();
    public List<KnowledgeNewCardInput?> NewCardPrevious { get; } = new();

    public void ShowView() { }
    public Result<EControllerResult> ShowModalView() => new(EControllerResult.Executed);
    public void RefreshView() => RefreshViewCount++;
    public void OnClosingView() { }

    public DialogResult ShowInfo(string info, string caption = "KNote", MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.Information)
    {
        ShownInfo.Add(info);
        return DialogResult.OK;
    }

    public bool Confirm(string question, string caption, bool cancelByDefault)
    {
        Asked.Add((question, caption, cancelByDefault));
        return Answer;
    }

    public KnowledgeNewCardInput AskNewCard(IReadOnlyList<string> profileClasses, IReadOnlyList<KnowledgeCardInfoDto> cards, KnowledgeNewCardInput previous)
    {
        NewCardPrevious.Add(previous);
        return NewCards.Count > 0 ? NewCards.Dequeue()! : null!;
    }

    // «Accept…» (5.5b): it gives the inputs of NewCards too; the candidates it was asked for.
    public List<KnowledgeCandidateDto> AcceptAsked { get; } = new();

    public KnowledgeNewCardInput AskAcceptCandidate(IReadOnlyList<string> profileClasses, IReadOnlyList<KnowledgeCardInfoDto> cards,
        KnowledgeCandidateDto candidate, KnowledgeNewCardInput previous)
    {
        AcceptAsked.Add(candidate);
        return AskNewCard(profileClasses, cards, previous);
    }

    // «Add to a card…» (5.5c): the card given (null: cancelled), and what it was asked with.
    public Guid? CardToAdd { get; set; }
    public bool ProposeVariant { get; set; }
    public List<KnowledgeAddToCardInput> CardToAddAsked { get; } = new();

    public KnowledgeAddToCardChoice AskCardToAdd(KnowledgeAddToCardInput input)
    {
        CardToAddAsked.Add(input);
        return CardToAdd is Guid id ? new KnowledgeAddToCardChoice(id, ProposeVariant) : null!;
    }

    // «Mark as reviewed» (5.4b): the comment given (null: cancelled), and the items it was asked for.
    public string? ReviewComment { get; set; } = "";
    public List<KnowledgeReviewItemDto> ReviewCommentAsked { get; } = new();

    public string AskReviewComment(KnowledgeReviewItemDto item)
    {
        ReviewCommentAsked.Add(item);
        return ReviewComment!;
    }

    public Control PanelView() => throw new NotSupportedException($"{nameof(PanelView)} not configured for this test");
    public void ConfigureEmbededMode() { }
    public void ConfigureWindowMode() { }
}
