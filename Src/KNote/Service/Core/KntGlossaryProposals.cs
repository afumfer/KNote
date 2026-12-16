using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using Microsoft.Extensions.Logging;

namespace KNote.Service.Core;

/// <summary>
/// The terms proposed for the glossary (KNote Atlas, stage 5, K21-K23; GlossaryProposalRules), in AI/AI_GLOSSARY_PROPOSALS: the ones the AI
/// gives when it writes a card and the other names of a card a person proposes. Only accepting one, by a person, changes the glossary: a
/// row added to its table, or a variant in the row of its term; never a term nor a meaning that is there.
/// </summary>
internal static class KntGlossaryProposals
{
    // Two people of the same Server accepting at once: the glossary is a note, read and saved whole.
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> WriteLocks = new();

    public static async Task<GlossaryProposalsDto> ReadAsync(IKntService service) =>
        Proposals(await KntAiValues.ReadAsync(service, KntConst.AiGlossaryProposalsKey).ConfigureAwait(false));

    /// <summary>The terms of the glossary; none without one.</summary>
    public static async Task<List<GlossaryTermDto>> TermsAsync(IKntService service)
    {
        var note = await KntAtlasNotes.FindFirstAsync(service, KntConst.GlossaryTag, new Result()).ConfigureAwait(false);
        return note == null ? new List<GlossaryTermDto>() : GlossaryTable.Parse(KntAtlasNotes.Text(service, note)).Terms;
    }

    /// <summary>The proposals that wait, without what is in the glossary now, and whether each variant needs the meaning of its term.</summary>
    public static async Task<List<GlossaryProposalDto>> WaitingAsync(IKntService service)
    {
        var forms = GlossaryProposalRules.Forms(await TermsAsync(service));
        var waiting = GlossaryProposalRules.Waiting(await ReadAsync(service), forms);
        foreach (var proposal in waiting)
            proposal.NeedsMeaning = proposal.VariantOf != null && !forms.Contains(GlossaryProposalRules.Key(proposal.VariantOf));
        return waiting;
    }

    /// <summary>The terms the notes of a card write that are not to be proposed (K21).</summary>
    public static async Task<List<string>> KnownTermsAsync(IKntService service, IEnumerable<PeriodNoteDto> notes) =>
        GlossaryProposalRules.KnownIn((notes ?? Enumerable.Empty<PeriodNoteDto>()).SelectMany(n => new[] { n.Topic, n.Text }),
            await TermsAsync(service), await ReadAsync(service));

    /// <summary>The terms the AI gave with a card that is saved already: a failure here is only logged.</summary>
    public static async Task AddFromCardAsync(IKntService service, NoteInfoDto note, string name, KnowledgeCardSaveDto card, DateTime date)
    {
        if (string.IsNullOrWhiteSpace(card.GlossaryTerms))
            return;
        try
        {
            var sources = card.Prepared.Sources;
            var forms = GlossaryProposalRules.Forms(await TermsAsync(service));
            var known = forms.Concat((await ReadAsync(service)).Dismissed.Select(d => d.Key)).ToHashSet();
            var proposals = GlossaryProposalRules.Read(card.GlossaryTerms, sources.Notes, known, sources.CitationMark);
            if (proposals.Count == 0)
                return;
            foreach (var proposal in proposals)
            {
                proposal.Card = new AtlasNoteRefDto { NoteId = note.NoteId, NoteNumber = note.NoteNumber, Topic = name, ModificationDateTime = date };
                proposal.Date = date;
            }
            var written = await KntAiValues.UpdateAsync(service, KntConst.AiGlossaryProposalsKey, Proposals, stored =>
            {
                GlossaryProposalRules.Add(stored, proposals, forms);
                return Task.FromResult(true);
            });
            if (!written)
                service.Logger?.LogWarning("KNote Atlas: the terms of «{card}» could not be proposed for the glossary.", name);
        }
        catch (Exception ex)
        {
            service.Logger?.LogWarning(ex, "KNote Atlas: the terms of «{card}» could not be proposed for the glossary.", name);
        }
    }

    /// <summary>Another name of a card proposed by a person (5.6). False: it is the name of the card, it is in the glossary, it can't be a
    /// term, or it could not be written.</summary>
    public static async Task<bool> AddVariantAsync(IKntService service, string variant, KnowledgeCardInfoDto card, DateTime date)
    {
        var term = GlossaryProposalRules.Clean(variant);
        var key = GlossaryProposalRules.Key(term);
        if (GlossaryProposalRules.TermError(term) != null || GlossaryProposalRules.TermError(card.Name) != null || key == GlossaryProposalRules.Key(card.Name)
            || GlossaryProposalRules.Forms(await TermsAsync(service)).Contains(key))
            return false;
        return await KntAiValues.UpdateAsync(service, KntConst.AiGlossaryProposalsKey, Proposals, stored =>
        {
            GlossaryProposalRules.AddVariant(stored, new GlossaryProposalDto
            {
                Key = key, Term = term, VariantOf = GlossaryProposalRules.Clean(card.Name), ProposedBy = service.UserIdentityName, Date = date,
                Card = new AtlasNoteRefDto { NoteId = card.NoteId, NoteNumber = card.NoteNumber, Topic = card.Name, ModificationDateTime = date }
            });
            return Task.FromResult(true);
        });
    }

    /// <summary>A proposal out of the list (dismiss: the AI doesn't propose it again). Whether there is nothing left to do.</summary>
    public static async Task<bool> RemoveAsync(IKntService service, string key, bool dismiss)
    {
        var gone = false;
        return await KntAiValues.UpdateAsync(service, KntConst.AiGlossaryProposalsKey, Proposals, stored =>
        {
            gone = !GlossaryProposalRules.Remove(stored, key, dismiss, DateTime.Now);
            return Task.FromResult(!gone);
        }) || gone;
    }

    /// <summary>
    /// A change of the glossary (created, if there is none), saved as the change of the current user. change gives the new text, or the
    /// error to say. An HTML note is never changed: KNote can't add a row to its table without touching the rest.
    /// </summary>
    public static async Task WriteAsync(IKntService service, Func<string, (string Text, string Error)> change, ResultBase result)
    {
        var writeLock = WriteLocks.GetOrAdd(service.RepositoryRef?.ConnectionString ?? "", _ => new SemaphoreSlim(1, 1));
        await writeLock.WaitAsync();
        try
        {
            var glossary = await service.AtlasContext.CreateGlossaryAsync();
            if (!glossary.IsValid)
            {
                result.AddListErrorMessage(glossary.ListErrorMessage);
                return;
            }
            var note = glossary.Entity;
            if (KntAtlasNotes.IsHtml(note))
            {
                result.AddErrorMessage(KntGlossaryTexts.Html(note.NoteNumber));
                return;
            }
            var (text, error) = change(note.Description ?? "");
            if (error != null)
            {
                result.AddErrorMessage(error);
                return;
            }
            note.Description = text;
            var saved = await service.Notes.SaveAsync(note);
            if (!saved.IsValid)
                result.AddListErrorMessage(saved.ListErrorMessage);
        }
        finally
        {
            writeLock.Release();
        }
    }

    private static GlossaryProposalsDto Proposals(string json)
    {
        var stored = KntAiValues.Deserialize<GlossaryProposalsDto>(json);
        stored.Proposals = (stored.Proposals ?? new()).Where(p => !string.IsNullOrEmpty(p?.Key)).ToList();
        stored.Dismissed = (stored.Dismissed ?? new()).Where(d => !string.IsNullOrEmpty(d?.Key)).ToList();
        foreach (var proposal in stored.Proposals)
        {
            proposal.Notes ??= new();
            proposal.AlsoWrittenAs ??= new();
        }
        return stored;
    }
}

/// <summary>The texts of the proposals for the glossary, common to both apps.</summary>
public static class KntGlossaryTexts
{
    public const string Required = "The proposed term is required.";
    public const string NotThere = "That term is no longer in the list: somebody accepted or dismissed it, or it is in the glossary now.";
    public const string Busy = "The proposed terms are being changed by somebody else: try again.";

    public static string AlreadyThere(string term) => $"«{term}» is already in the glossary: nothing was added.";

    public static string MeaningRequired(string term) => $"«{term}» needs a meaning to be added to the glossary.";

    public static string Html(int noteNumber) =>
        $"The glossary, the note #{noteNumber}, is written in HTML: KNote only adds terms to one in Markdown. Add the term in the note editor.";
}
