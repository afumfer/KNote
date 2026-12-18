using System.ComponentModel;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace KNote.Ai;

// The actions of the assistant on the knowledge of the repository (KNote Atlas, stage 6, 6.2, L6-L9, AiKnowledgeActionRules):
// extract_knowledge starts an extraction in the background, as «Extract knowledge» and with the same model, always with its card (as
// process_document, whose host and run it uses); propose_card adds a candidate to the knowledge base, only when the user asks for it.
public partial class KNoteAiTools
{
    private IEnumerable<AITool> GetKnowledgeActionTools()
    {
        yield return AIFunctionFactory.Create(ExtractKnowledgeAsync, new AIFunctionFactoryOptions
        {
            Name = AiActionRules.ExtractKnowledge,
            Description = "Starts, in the background, a written work made from everything the notes say about a subject (a study guide, a " +
                "catalog, a report, a timeline, a synthesis) in a new note that cites them. Use it when the user asks for such a work: do " +
                "not read the notes to write it yourself. Not for a question: answer it here. It takes minutes or more, so it is proposed " +
                "to the user, who has to confirm it: until then it is not done, and when it is accepted it only starts."
        });

        yield return AIFunctionFactory.Create(ProposeCardAsync, new AIFunctionFactoryOptions
        {
            Name = AiActionRules.ProposeCard,
            Description = "Proposes a knowledge card (in Spanish, «ficha») about a subject: a name and the notes that talk about it, for the " +
                "knowledge base of the repository. When the user asks to propose or create a card about something, or «about this», call it " +
                "at once with the subject you were talking about and the notes you read or cited: do not write the card yourself and do not " +
                "ask. A card about a wider subject is not the same one; if there is one with that name, it says so. Never suggest it " +
                "yourself. It is proposed to the user, who has to confirm it: until then it is not done."
        });
    }

    [Description("Proposes an extraction of knowledge.")]
    private async Task<string> ExtractKnowledgeAsync(
        [Description("What to write, in the user's language and in their own words, without adding anything you know about it (e.g. 'Study guide about the networks of the Sinclair QL'). Without the folder, the dates, the length nor the language: they have their own parameters.")]
        string request,
        [Description("synthesis (by default), study guide, catalog, report, timeline or story with photos.")]
        string format = null,
        [Description("The length: about how many words, a number from 300 to 5000 (e.g. 800). By default, 1500.")]
        int? words = null,
        [Description("Only the notes of this folder and its subfolders: its name, its path or its number. Only if the user names one.")]
        string folder = null,
        [Description("Only the notes modified on this day or later (yyyy-MM-dd). Only if the user gives a period.")]
        string modifiedFrom = null,
        [Description("Only the notes modified on this day or earlier (yyyy-MM-dd).")]
        string modifiedTo = null,
        [Description("The language to write it in, in English (e.g. Spanish). By default, the one of the request.")]
        string language = null,
        CancellationToken cancellationToken = default)
    {
        if (ExtractionPlanRules.RequestError(request) is string requestError)
            return $"Error: {requestError}";
        var (extractionFormat, formatError) = AiKnowledgeActionRules.Format(format);
        if (formatError != null)
            return formatError;
        if (!TryParseDay(modifiedFrom, out var from, out var dayError) || !TryParseDay(modifiedTo, out var to, out dayError))
            return dayError;
        if (ExtractionSectionRules.PeriodError(from, to) is string periodError)
            return $"Error: {periodError}";

        Guid? folderId = null;
        string folderPath = null;
        if (!string.IsNullOrWhiteSpace(folder))
        {
            var (folders, foldersError) = await GetFoldersAsync();
            if (foldersError != null)
                return foldersError;
            var (found, findError) = folders.Find(folder);
            if (findError != null)
                return findError;
            folderId = found.FolderId;
            folderPath = folders.Path(found.FolderId);
        }

        var extraction = ExtractionSectionRules.Request(request, extractionFormat.Value, words ?? AiKnowledgeActionRules.Words(request), folderId, from, to, null);
        var action = new AiActionDto
        {
            Kind = AiActionRules.ExtractKnowledge,
            Text = AiKnowledgeActionRules.ExtractionText(extraction, folderPath, language),
            Extraction = extraction,
            Language = EmptyToNull(language)
        };
        // Before the estimate, that asks the AI for the concepts.
        if (AiActionRules.IsRepeated(action, TurnActions, _earlierActions))
            return Repeated(action);

        var provider = await _host.GetDocumentModelAsync(_service);
        if (provider == null)
            return AiKnowledgeActionRules.NoModel;

        Result<DocumentProcessEstimateDto> estimate;
        try
        {
            estimate = await AiKnowledgeExtractor.EstimateAsync(_service, _host.CreateChatClient, provider, ExtractionRun(action, provider), _service.Logger, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _service.Logger?.LogWarning(ex, "KNote Atlas: the extraction the assistant proposes could not be estimated.");
            return $"Error: the model «{provider.Model}», that would write it, did not answer: {ex.Message}";
        }
        if (!estimate.IsValid)
            return $"Error: {estimate.ErrorMessage}";
        if (estimate.Entity.Notes == 0)
            return AiKnowledgeActionRules.NoNotes(estimate.Entity.Extraction?.Concepts);

        estimate.Entity.JobsAhead = _host.AiJobsAhead();
        extraction.Concepts = estimate.Entity.Extraction?.Concepts;
        action.Content = AiKnowledgeActionRules.ExtractionDetail(estimate.Entity, provider.Provider);
        return await ProposeAsync(action);
    }

    private static DocumentProcessRequestDto ExtractionRun(AiActionDto action, AiProviderRef provider) => new()
    {
        Kind = EnumDocumentProcessKind.Extraction,
        ProviderAlias = provider.Alias,
        Language = action.Language,
        Extraction = action.Extraction
    };

    [Description("Proposes a knowledge card.")]
    private async Task<string> ProposeCardAsync(
        [Description("The subject of the card, short, as the notes name it (e.g. 'Microdrives').")]
        string name,
        [Description("The NoteNumbers of the notes of the user that talk about it, the best ones first: the ones of this conversation. At most 20.")]
        int[] noteNumbers)
    {
        var cards = await _service.Knowledge.GetCardsAsync();
        if (!cards.IsValid)
            return $"Error reading the knowledge cards: {cards.ErrorMessage}";
        if (KnowledgeRules.NameError(name, cards.Entity) is string nameError)
            return $"Error: {nameError}";
        var candidates = await _service.Knowledge.GetCandidatesAsync();
        var key = KnowledgeCandidateRules.Key(name);
        if (candidates.IsValid && candidates.Entity.Candidates.Any(c => c.Key == key && KnowledgeCandidateRules.IsProposed(c)))
            return $"Error: {KntKnowledgeCandidateTexts.Proposed(KnowledgeRules.Name(name))} Tell the user so.";

        var (kinds, _) = await GetKNoteKindsAsync(1);
        var notes = new List<NoteMinimalDto>();
        foreach (var number in (noteNumbers ?? []).Distinct())
        {
            if (notes.Count == AiKnowledgeActionRules.MaxCardNotes)
                break;
            var (note, _) = await FindCitedNoteAsync(number);
            if (note != null && !kinds.ContainsKey(note.NoteId))
                notes.Add(note);
        }
        if (notes.Count == 0)
            return AiKnowledgeActionRules.CardNeedsNotes;

        return await ProposeAsync(new AiActionDto
        {
            Kind = AiActionRules.ProposeCard,
            Text = AiKnowledgeActionRules.CardText(name, notes.Select(n => n.NoteNumber).ToList()),
            Topic = KnowledgeRules.Name(name),
            NoteIds = notes.Select(n => n.NoteId).ToList()
        });
    }
}
