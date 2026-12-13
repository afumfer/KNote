using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;

namespace KNote.Service.ServicesCommands;

// KNote Atlas, stage 2 (CU-43, D21): a document of a note ready to be summarized. A document not read yet is read now and its
// text kept, as «Read document» does (the index reads it too).
[KntAuthorize(EnumRoles.Staff)]
public class KntSummaryPrepareDocumentAsyncCommand : KntCommandServiceBase<Guid, Result<DocumentToSummarizeDto>>
{
    public KntSummaryPrepareDocumentAsyncCommand(IKntService service, Guid resourceId) : base(service, resourceId)
    {

    }

    public override async Task<Result<DocumentToSummarizeDto>> Execute()
    {
        var result = new Result<DocumentToSummarizeDto>();

        var (resource, note) = await KntResourceContent.GetDescribableAsync(Service, Param, result);
        if (!result.IsValid)
            return result;
        var format = DocumentTextRules.FormatOf(resource.FileType, resource.Name);
        if (format == EnumDocumentFormat.None)
        {
            result.AddErrorMessage(KntSummaryTexts.NotADocument);
            return result;
        }

        var kept = await Repository.Notes.GetResourceTextAsync(Param);
        if (!kept.IsValid)
        {
            result.AddListErrorMessage(kept.ListErrorMessage);
            return result;
        }
        var text = kept.Entity;
        if (text == null || text.State == EnumExtractedState.NotRead)
        {
            var (outcome, read) = await KntDocuments.ReadAndSaveAsync(Service, Param);
            var error = KntSummaryTexts.ReadError(outcome);
            if (error != null)
            {
                result.AddErrorMessage(error);
                return result;
            }
            text = read;
        }
        if (text.State == EnumExtractedState.Unreadable)
        {
            result.AddErrorMessage(AiDocumentRules.UnreadableMessage);
            return result;
        }

        var paged = DocumentTextRules.IsPaged(format, text.Text);
        var pages = DocumentTextRules.Pages(text.Text);
        result.Entity = new DocumentToSummarizeDto
        {
            ResourceId = resource.ResourceId,
            ResourceName = resource.Name,
            FileName = resource.NameOut,
            FileType = resource.FileType,
            Paged = paged,
            PagesCount = paged ? pages.Count : 1,
            MissingPages = SummaryPieces.FromDocument(text.Text, paged).MissingPages,
            NoteId = note.NoteId,
            NoteNumber = note.NoteNumber,
            NoteTopic = note.Topic,
            FolderId = note.FolderId,
            Text = text.Text ?? ""
        };
        if (string.IsNullOrWhiteSpace(result.Entity.Text) || pages.All(p => string.IsNullOrWhiteSpace(p.Text)))
            result.AddErrorMessage(KntSummaryTexts.NoText);
        return result;
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntSummaryGetStateAsyncCommand : KntCommandServiceBase<Result<SummaryStateDto>>
{
    public KntSummaryGetStateAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<SummaryStateDto>> Execute() =>
        new Result<SummaryStateDto>(await KntSummaryState.ReadAsync(Service) ?? new SummaryStateDto());
}

// The summary of a document in a new note (D17, D21): of the type @KNoteSummary, in the folder of the note of the document and
// related to it; the summary as the AI wrote it, attached and locked, so that the stage 4 doesn't describe it. The note of the
// document is not touched (nor its date). The type of note and the type of relation are created the first time.
[KntAuthorize(EnumRoles.Staff)]
public class KntSummarySaveDocumentSummaryAsyncCommand : KntCommandServiceBase<DocumentSummarySaveDto, Result<NoteDto>>
{
    private const string BypassReason = "KNote Atlas: the type of the summaries and of their relations (stage 2)";

    public KntSummarySaveDocumentSummaryAsyncCommand(IKntService service, DocumentSummarySaveDto summary) : base(service, summary)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null || Param.ResourceId == Guid.Empty)
            result.AddErrorMessage("The document is required.");
        else if (string.IsNullOrWhiteSpace(Param.Summary))
            result.AddErrorMessage("The AI gave no summary.");
        else if (string.IsNullOrWhiteSpace(Param.Model))
            result.AddErrorMessage("The model that wrote the summary is required.");
        return result;
    }

    public override async Task<Result<NoteDto>> Execute()
    {
        var result = new Result<NoteDto>();

        var (resource, note) = await KntResourceContent.GetDescribableAsync(Service, Param.ResourceId, result);
        if (!result.IsValid)
            return result;
        if (resource.Name != Param.ExpectedResourceName)
        {
            result.AddErrorMessage(KntSummaryTexts.DocumentChanged);
            return result;
        }

        var summaryTypeId = await KntSystemNotes.EnsureNoteTypeAsync(Service, KntConst.SummaryTag,
            "Summaries written by KNote Atlas", BypassReason, result);
        var derivedFromId = await KntSystemNotes.EnsureTraceNoteTypeAsync(Service, KntConst.DerivedFromTraceNoteType,
            "Where a summary of KNote Atlas comes from", BypassReason, result);
        if (!result.IsValid)
            return result;

        var newNote = await Service.Notes.NewExtendedAsync(new NoteInfoDto { NoteTypeId = summaryTypeId });
        if (!newNote.IsValid)
        {
            result.AddListErrorMessage(newNote.ListErrorMessage);
            return result;
        }

        var now = DateTime.Now;
        var document = new DocumentToSummarizeDto
        {
            FileName = resource.NameOut,
            Paged = DocumentTextRules.IsPaged(DocumentTextRules.FormatOf(resource.FileType, resource.Name), Param.PagesCount),
            PagesCount = Param.PagesCount,
            NoteNumber = note.NoteNumber
        };
        var summary = newNote.Entity;
        summary.Topic = LongDocumentRules.NoteTopic(resource.NameOut);
        summary.Description = TextLineEndings.ToCrLf(LongDocumentRules.NoteDescription(document, Param, now));
        summary.Tags = "";
        summary.NoteTypeId = summaryTypeId;
        summary.FolderId = note.FolderId;
        summary.FolderDto = note.FolderDto;
        summary.Resources.Add(new ResourceDto
        {
            Name = $"{Guid.NewGuid()}_{LongDocumentRules.OriginalFileName(resource.NameOut)}",
            Description = LongDocumentRules.OriginalDescription(Param.Model, now),
            DescriptionByUser = true,
            FileType = "text/markdown",
            ContentArrayBytes = Encoding.UTF8.GetBytes(TextLineEndings.ToCrLf(Param.Summary))
        });
        summary.TraceNotesTo.Add(new TraceNoteDto { ToId = note.NoteId, TraceNoteTypeId = derivedFromId, Weight = 1.0 });

        var saved = await Service.Notes.SaveExtendedAsync(summary);
        if (!saved.IsValid)
        {
            result.AddListErrorMessage(saved.ListErrorMessage);
            return result;
        }

        // The pace of the model, for the next estimates (D18).
        var state = await KntSummaryState.ReadAsync(Service) ?? new SummaryStateDto();
        if (SummaryEstimate.Pace(Param.CharactersRead, Param.Seconds) is double pace)
            state.SecondsPer1000Characters[Param.Model] = pace;
        state.LastRunDateTime = now;
        await KntSummaryState.WriteAsync(Service, state);

        result.Entity = saved.Entity.GetSimpleDto<NoteDto>();
        return result;
    }
}

// KNote Atlas, stage 2 (CU-43, D21, 2.1b): a part of the translation of a document. The first one creates the note of the translation
// (@KNoteTranslation, in the folder of the note of the document and related to it, with the translation as its text, 2.1b2); the next
// ones are added to that text, only if it goes on from where it was: its header is written again and what somebody changed in the
// translation is kept. The note keeps how far it went in a hidden comment (DocumentTranslationRules.Marker). The note of the document
// is not touched (nor its date).
[KntAuthorize(EnumRoles.Staff)]
public class KntSummarySaveDocumentTranslationAsyncCommand : KntCommandServiceBase<DocumentTranslationSaveDto, Result<NoteDto>>
{
    private const string BypassReason = "KNote Atlas: the type of the translations and of their relations (stage 2)";

    public KntSummarySaveDocumentTranslationAsyncCommand(IKntService service, DocumentTranslationSaveDto translation) : base(service, translation)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null || Param.ResourceId == Guid.Empty)
            result.AddErrorMessage("The document is required.");
        else if (string.IsNullOrWhiteSpace(Param.Language))
            result.AddErrorMessage(KntSummaryTexts.LanguageRequired);
        else if (string.IsNullOrWhiteSpace(Param.Model))
            result.AddErrorMessage("The model that translated is required.");
        else if (Param.Text == null || Param.Parts <= 0 || Param.FromPart < 0 || Param.NextPart <= Param.FromPart || Param.NextPart > Param.Parts)
            result.AddErrorMessage("The part of the translation is not valid.");
        return result;
    }

    public override async Task<Result<NoteDto>> Execute()
    {
        var result = new Result<NoteDto>();

        var (resource, note) = await KntResourceContent.GetDescribableAsync(Service, Param.ResourceId, result);
        if (!result.IsValid)
            return result;
        if (resource.Name != Param.ExpectedResourceName)
        {
            result.AddErrorMessage(KntSummaryTexts.DocumentChanged);
            return result;
        }

        var saved = Param.NoteId is Guid noteId
            ? await AddAsync(noteId, resource, note, result)
            : await CreateAsync(resource, note, result);
        if (!result.IsValid)
            return result;

        // The pace of the model, for the next estimates (D18).
        if (SummaryEstimate.Pace(Param.CharactersTranslated, Param.Seconds) is double pace)
        {
            var state = await KntSummaryState.ReadAsync(Service) ?? new SummaryStateDto();
            state.TranslationSecondsPer1000Characters[Param.Model] = pace;
            state.LastRunDateTime = DateTime.Now;
            await KntSummaryState.WriteAsync(Service, state);
        }

        result.Entity = saved;
        return result;
    }

    private DocumentTranslationDto State(ResourceDto resource) => new()
    {
        Format = DocumentTranslationDto.CurrentFormat,
        ResourceId = resource.ResourceId,
        ResourceName = resource.Name,
        Language = Param.Language.Trim(),
        Model = Param.Model,
        Paged = Param.Paged,
        PagesCount = Param.PagesCount,
        Parts = Param.Parts,
        NextPart = Param.NextPart,
        NextPage = Param.NextPage
    };

    private async Task<NoteDto> CreateAsync(ResourceDto resource, NoteDto note, Result<NoteDto> result)
    {
        if (Param.FromPart != 0)
        {
            result.AddErrorMessage(KntSummaryTexts.TranslationChanged);
            return null;
        }

        var typeId = await KntSystemNotes.EnsureNoteTypeAsync(Service, KntConst.TranslationTag,
            "Translations written by KNote Atlas", BypassReason, result);
        var derivedFromId = await KntSystemNotes.EnsureTraceNoteTypeAsync(Service, KntConst.DerivedFromTraceNoteType,
            "Where a summary of KNote Atlas comes from", BypassReason, result);
        if (!result.IsValid)
            return null;

        var newNote = await Service.Notes.NewExtendedAsync(new NoteInfoDto { NoteTypeId = typeId });
        if (!newNote.IsValid)
        {
            result.AddListErrorMessage(newNote.ListErrorMessage);
            return null;
        }

        var translation = newNote.Entity;
        translation.Topic = DocumentTranslationRules.NoteTopic(resource.NameOut, Param.Language);
        translation.Description = Description(State(resource), resource, note, Param.Text);
        translation.Tags = "";
        translation.NoteTypeId = typeId;
        translation.FolderId = note.FolderId;
        translation.FolderDto = note.FolderDto;
        translation.TraceNotesTo.Add(new TraceNoteDto { ToId = note.NoteId, TraceNoteTypeId = derivedFromId, Weight = 1.0 });

        var saved = await Service.Notes.SaveExtendedAsync(translation);
        if (!saved.IsValid)
        {
            result.AddListErrorMessage(saved.ListErrorMessage);
            return null;
        }
        return saved.Entity.GetSimpleDto<NoteDto>();
    }

    private async Task<NoteDto> AddAsync(Guid noteId, ResourceDto resource, NoteDto note, Result<NoteDto> result)
    {
        var resTranslation = await Service.Notes.GetAsync(noteId);
        var translation = resTranslation.IsValid ? resTranslation.Entity : null;
        var stored = translation?.NoteTypeDto?.Name == KntConst.TranslationTag ? DocumentTranslationRules.ReadMarker(translation.Description) : null;
        if (stored == null || stored.ResourceId != resource.ResourceId || stored.ResourceName != resource.Name
            || stored.NextPart != Param.FromPart || stored.Parts != Param.Parts
            || !string.Equals(stored.Language, Param.Language.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            result.AddErrorMessage(KntSummaryTexts.TranslationChanged);
            return null;
        }

        // What was translated (with what somebody changed in it) and the new part, under the header of now.
        translation.Description = Description(State(resource), resource, note, DocumentTranslationRules.Body(translation.Description) + Param.Text);
        var saved = await Service.Notes.SaveAsync(translation);
        if (!saved.IsValid)
        {
            result.AddListErrorMessage(saved.ListErrorMessage);
            return null;
        }
        return saved.Entity;
    }

    private string Description(DocumentTranslationDto state, ResourceDto resource, NoteDto note, string body) => TextLineEndings.ToCrLf(
        DocumentTranslationRules.NoteDescription(state, resource.NameOut, note.NoteNumber, Param.MissingPages, DateTime.Now, body));
}

// KNote Atlas, stage 2 (2.1b): the translations of a document (the notes @KNoteTranslation related to its note whose hidden comment
// says that document), the last one first, to go on with one that is not finished («Continue»).
[KntAuthorize(EnumRoles.Guest)]
public class KntSummaryGetDocumentTranslationsAsyncCommand : KntCommandServiceBase<Guid, Result<List<DocumentTranslationDto>>>
{
    public KntSummaryGetDocumentTranslationsAsyncCommand(IKntService service, Guid resourceId) : base(service, resourceId)
    {

    }

    public override async Task<Result<List<DocumentTranslationDto>>> Execute()
    {
        var result = new Result<List<DocumentTranslationDto>>();

        var (resource, note) = await KntResourceContent.GetDescribableAsync(Service, Param, result);
        if (!result.IsValid)
            return result;

        var relations = await Service.Notes.GetTraceNotesFromAsync(note.NoteId);
        if (!relations.IsValid)
        {
            result.AddListErrorMessage(relations.ListErrorMessage);
            return result;
        }

        var translations = new List<DocumentTranslationDto>();
        foreach (var fromId in (relations.Entity ?? new()).Select(r => r.FromId).Distinct())
        {
            var from = await Service.Notes.GetAsync(fromId);
            if (!from.IsValid || from.Entity?.NoteTypeDto?.Name != KntConst.TranslationTag)
                continue;
            var translation = DocumentTranslationRules.ReadMarker(from.Entity.Description);
            if (translation == null || translation.ResourceId != resource.ResourceId)
                continue;
            translation.NoteId = from.Entity.NoteId;
            translation.NoteNumber = from.Entity.NoteNumber;
            translations.Add(translation);
        }

        result.Entity = translations.OrderByDescending(t => t.NoteNumber).ToList();
        return result;
    }
}

// KNote Atlas, stage 2 (2.2, D3): the noise policy of the repository, without the types and folders that no longer exist.
[KntAuthorize(EnumRoles.Guest)]
public class KntSummaryGetNoisePolicyAsyncCommand : KntCommandServiceBase<Result<NoisePolicyDto>>
{
    public KntSummaryGetNoisePolicyAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<NoisePolicyDto>> Execute()
    {
        var context = await KntNoisePolicy.LoadContextAsync(Service);
        return new Result<NoisePolicyDto>(context.Clean(await KntNoisePolicy.ReadAsync(Service)));
    }
}

// The noise policy kept: without the types and folders that don't exist, nor KNote's own ones (always out, D4). It gives what was kept.
[KntAuthorize(EnumRoles.ProjectManager)]
public class KntSummarySaveNoisePolicyAsyncCommand : KntCommandServiceBase<NoisePolicyDto, Result<NoisePolicyDto>>
{
    public KntSummarySaveNoisePolicyAsyncCommand(IKntService service, NoisePolicyDto policy) : base(service, policy)
    {

    }

    public override async Task<Result<NoisePolicyDto>> Execute()
    {
        var result = new Result<NoisePolicyDto>();
        var context = await KntNoisePolicy.LoadContextAsync(Service);
        var before = context.Clean(await KntNoisePolicy.ReadAsync(Service));
        var policy = context.Clean(Param);
        var written = await KntNoisePolicy.WriteAsync(Service, policy);
        if (!written.IsValid)
        {
            result.AddListErrorMessage(written.ListErrorMessage);
            return result;
        }
        result.Entity = policy;

        // Its history (H.2b): the types and folders that entered it or left it, by their names.
        var types = (await Repository.NoteTypes.GetAllAsync()).Entity ?? new();
        var folders = (await Repository.Folders.GetAllAsync()).Entity ?? new();
        var folderPaths = new Dictionary<Guid, string>();
        foreach (var id in before.ExcludedFolderIds.Concat(policy.ExcludedFolderIds).Distinct())
            folderPaths[id] = await KntHistory.FolderPathAsync(Service, id) ?? folders.FirstOrDefault(f => f.FolderId == id)?.Name;
        await KntHistory.NoteStructureAsync(Service, HistoryEntities.SystemValue, HistoryRules.SettingId(KntConst.AiScope, KntConst.AiNoisePolicyKey),
            KntHistory.NoisePolicyTitle, StructureChangeDescriber.NoisePolicy(before, policy,
                id => types.FirstOrDefault(t => t.NoteTypeId == id)?.Name, id => folderPaths.TryGetValue(id, out var path) ? path : null));
        return result;
    }
}

// How many notes a noise policy (the one being edited, saved or not) leaves out of the summaries, and why (NoiseRules).
[KntAuthorize(EnumRoles.Guest)]
public class KntSummaryCountNoiseAsyncCommand : KntCommandServiceBase<NoisePolicyDto, Result<NoiseCountDto>>
{
    public KntSummaryCountNoiseAsyncCommand(IKntService service, NoisePolicyDto policy) : base(service, policy)
    {

    }

    public override async Task<Result<NoiseCountDto>> Execute()
    {
        var result = new Result<NoiseCountDto>();
        var notes = await Repository.Notes.GetClassificationsAsync();
        if (!notes.IsValid)
        {
            result.AddListErrorMessage(notes.ListErrorMessage);
            return result;
        }
        var context = await KntNoisePolicy.LoadContextAsync(Service);
        result.Entity = NoiseRules.Count(notes.Entity, context.Clean(Param), context.KNoteNoteTypeIds, context.KNoteFolderIds);
        return result;
    }
}

// KNote Atlas, stage 2 (2.3, CU-15): the selection of the notes of a summary, without the AI (KntNoteSelection); nothing is written.
[KntAuthorize(EnumRoles.Staff)]
public class KntSummaryPrepareSelectionAsyncCommand : KntCommandServiceBase<NoteSelectionRequestDto, Result<NoteSelectionResultDto>>
{
    private readonly CancellationToken _cancellationToken;

    public KntSummaryPrepareSelectionAsyncCommand(IKntService service, NoteSelectionRequestDto request, CancellationToken cancellationToken)
        : base(service, request)
    {
        _cancellationToken = cancellationToken;
    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null)
            result.AddErrorMessage("The period of the selection is required.");
        else if (Param.To.Date < Param.From.Date)
            result.AddErrorMessage(KntNoteSelection.PeriodError);
        return result;
    }

    public override async Task<Result<NoteSelectionResultDto>> Execute()
    {
        var result = new Result<NoteSelectionResultDto>();
        result.Entity = await KntNoteSelection.BuildAsync(Service, Param, _cancellationToken, result);
        return result;
    }
}

// The changes of «Review selection» kept in «Note relevance» (KntRelevanceNotes, D10, S3, S4): a Staff writes that protected
// system note through this command (inside KntAuthorizationBypass); a change of a note of KNote's own is not kept.
[KntAuthorize(EnumRoles.Staff)]
public class KntSummarySaveRelevanceCorrectionsAsyncCommand : KntCommandServiceBase<RelevanceCorrectionsSaveDto, Result<List<RelevanceCorrectionDto>>>
{
    public KntSummarySaveRelevanceCorrectionsAsyncCommand(IKntService service, RelevanceCorrectionsSaveDto changes) : base(service, changes)
    {

    }

    public override async Task<Result<List<RelevanceCorrectionDto>>> Execute()
    {
        var result = new Result<List<RelevanceCorrectionDto>>();
        var changes = (Param?.Changes ?? new List<RelevanceCorrectionChangeDto>())
            .GroupBy(c => c.NoteId).Select(g => g.Last()).ToList();

        // KNote's own notes are always out: they are not corrected.
        var context = await KntNoisePolicy.LoadContextAsync(Service);
        var notes = await Repository.Notes.GetClassificationsAsync();
        if (!notes.IsValid)
        {
            result.AddListErrorMessage(notes.ListErrorMessage);
            return result;
        }
        var kNoteNotes = notes.Entity
            .Where(n => (n.NoteTypeId is Guid t && context.KNoteNoteTypeIds.Contains(t)) || context.KNoteFolderIds.Contains(n.FolderId))
            .Select(n => n.NoteId).ToHashSet();
        changes = changes.Where(c => !kNoteNotes.Contains(c.NoteId)).ToList();

        result.Entity = await KntRelevanceNotes.SaveCorrectionsAsync(Service, changes, result);
        return result;
    }
}

// KNote Atlas, stage 2 (2.4, D9): doubtful notes as the AI reads them, with the same fingerprint as the selection.
[KntAuthorize(EnumRoles.Staff)]
public class KntSummaryGetNotesToClassifyAsyncCommand : KntCommandServiceBase<List<Guid>, Result<List<NoteToClassifyDto>>>
{
    public KntSummaryGetNotesToClassifyAsyncCommand(IKntService service, List<Guid> noteIds) : base(service, noteIds)
    {

    }

    public override async Task<Result<List<NoteToClassifyDto>>> Execute()
    {
        var result = new Result<List<NoteToClassifyDto>>();
        result.Entity = await KntNoteSelection.ToClassifyAsync(Service, Param, result);
        return result;
    }
}

// The answers of the AI kept in «Note relevance» (KntRelevanceNotes, D10), for a Staff (inside KntAuthorizationBypass). The answers
// of notes of KNote's own are not kept.
[KntAuthorize(EnumRoles.Staff)]
public class KntSummarySaveRelevanceAiAnswersAsyncCommand : KntCommandServiceBase<RelevanceAiAnswersSaveDto, Result<List<RelevanceAiAnswerDto>>>
{
    public KntSummarySaveRelevanceAiAnswersAsyncCommand(IKntService service, RelevanceAiAnswersSaveDto answers) : base(service, answers)
    {

    }

    public override async Task<Result<List<RelevanceAiAnswerDto>>> Execute()
    {
        var result = new Result<List<RelevanceAiAnswerDto>>();
        var answers = (Param?.Answers ?? new List<RelevanceAiAnswerDto>()).Where(a => a.NoteId != Guid.Empty)
            .GroupBy(a => a.NoteId).Select(g => g.Last()).ToList();

        var context = await KntNoisePolicy.LoadContextAsync(Service);
        var notes = await Repository.Notes.GetClassificationsAsync();
        if (!notes.IsValid)
        {
            result.AddListErrorMessage(notes.ListErrorMessage);
            return result;
        }
        var kNoteNotes = notes.Entity
            .Where(n => (n.NoteTypeId is Guid t && context.KNoteNoteTypeIds.Contains(t)) || context.KNoteFolderIds.Contains(n.FolderId))
            .Select(n => n.NoteId).ToHashSet();
        answers = answers.Where(a => !kNoteNotes.Contains(a.NoteId)).ToList();

        await KntRelevanceNotes.SaveAiAnswersAsync(Service, answers, result);
        if (result.IsValid)
            result.Entity = answers;
        return result;
    }
}

// KNote Atlas, stage 2 (2.5, CU-16): a period summary ready to be read (KntNoteSelection.PreparePeriodAsync); nothing is written.
[KntAuthorize(EnumRoles.Staff)]
public class KntSummaryPreparePeriodAsyncCommand : KntCommandServiceBase<PeriodSummaryRequestDto, Result<PeriodSummaryPreparedDto>>
{
    private readonly CancellationToken _cancellationToken;

    public KntSummaryPreparePeriodAsyncCommand(IKntService service, PeriodSummaryRequestDto request, CancellationToken cancellationToken)
        : base(service, request)
    {
        _cancellationToken = cancellationToken;
    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param?.Selection == null)
            result.AddErrorMessage("The period of the summary is required.");
        else if (Param.Selection.To.Date < Param.Selection.From.Date)
            result.AddErrorMessage(KntNoteSelection.PeriodError);
        return result;
    }

    public override async Task<Result<PeriodSummaryPreparedDto>> Execute()
    {
        var result = new Result<PeriodSummaryPreparedDto>();
        result.Entity = await KntNoteSelection.PreparePeriodAsync(Service, Param, _cancellationToken, result);
        return result;
    }
}

// A period summary in a new note (2.5, D5, D17, P5): of the type @KNoteSummary, in the folder «KNote Summary» (created the first time,
// not a system folder: the summaries are notes as any other), with the summary as the AI wrote it attached and locked, so that the
// stage 4 doesn't describe it. No note of the period is touched (nor its date). Its relations with each note come in 2.6.
[KntAuthorize(EnumRoles.Staff)]
public class KntSummarySavePeriodSummaryAsyncCommand : KntCommandServiceBase<PeriodSummarySaveDto, Result<NoteDto>>
{
    private const string BypassReason = "KNote Atlas: the type and the folder of the summaries (stage 2)";

    public KntSummarySavePeriodSummaryAsyncCommand(IKntService service, PeriodSummarySaveDto summary) : base(service, summary)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param?.Request?.Selection == null)
            result.AddErrorMessage("The period of the summary is required.");
        else if (string.IsNullOrWhiteSpace(Param.Executive) && (Param.Sections?.All(s => string.IsNullOrWhiteSpace(s.Text)) ?? true))
            result.AddErrorMessage("The AI gave no summary.");
        else if (Param.Prepared?.Notes == null || Param.Prepared.Notes.Count == 0)
            result.AddErrorMessage(PeriodSummaryRules.NoNotes);
        else if (string.IsNullOrWhiteSpace(Param.Model))
            result.AddErrorMessage("The model that wrote the summary is required.");
        return result;
    }

    public override async Task<Result<NoteDto>> Execute()
    {
        var result = new Result<NoteDto>();

        var summaryTypeId = await KntSystemNotes.EnsureNoteTypeAsync(Service, KntConst.SummaryTag,
            "Summaries written by KNote Atlas", BypassReason, result);
        var folder = await KntSystemNotes.EnsureFolderAsync(Service, KntConst.SummaryFolderName, BypassReason, result);
        var derivedFromId = await KntSystemNotes.EnsureTraceNoteTypeAsync(Service, KntConst.DerivedFromTraceNoteType,
            "Where a summary of KNote Atlas comes from", BypassReason, result);
        if (!result.IsValid)
            return result;

        // The notes it comes from that still exist and are not KNote's own: the caller is not trusted (D17).
        var classifications = await Service.Repository.Notes.GetClassificationsAsync();
        if (!classifications.IsValid)
        {
            result.AddListErrorMessage(classifications.ListErrorMessage);
            return result;
        }
        var context = await KntNoisePolicy.LoadContextAsync(Service);
        var sources = classifications.Entity
            .Where(n => !context.KNoteFolderIds.Contains(n.FolderId) && !(n.NoteTypeId is Guid t && context.KNoteNoteTypeIds.Contains(t)))
            .Select(n => n.NoteId).ToHashSet();

        var newNote = await Service.Notes.NewExtendedAsync(new NoteInfoDto { NoteTypeId = summaryTypeId });
        if (!newNote.IsValid)
        {
            result.AddListErrorMessage(newNote.ListErrorMessage);
            return result;
        }

        string folderPath = null;
        if (Param.Request.Selection.FolderId is Guid folderId)
        {
            var path = await Service.Folders.GetPathAsync(folderId);
            folderPath = path.IsValid ? path.Entity : null;
        }

        var now = DateTime.Now;
        var subject = string.IsNullOrWhiteSpace(Param.Request.Subject) ? PeriodSummaryRules.DefaultSubject(Param.Request.Selection) : Param.Request.Subject.Trim();
        var summary = newNote.Entity;
        summary.Topic = subject;
        summary.Description = TextLineEndings.ToCrLf(PeriodSummaryDocument.Build(Param, folderPath, now));
        summary.Tags = "";
        summary.NoteTypeId = summaryTypeId;
        var folderDto = await Service.Folders.GetAsync(folder.FolderId);
        if (!folderDto.IsValid)
        {
            result.AddListErrorMessage(folderDto.ListErrorMessage);
            return result;
        }
        summary.FolderId = folder.FolderId;
        summary.FolderDto = folderDto.Entity;
        summary.Resources.Add(new ResourceDto
        {
            Name = $"{Guid.NewGuid()}_{PeriodSummaryRules.OriginalFileName(subject)}",
            Description = PeriodSummaryRules.OriginalDescription(Param.Model, now),
            DescriptionByUser = true,
            FileType = "text/markdown",
            ContentArrayBytes = Encoding.UTF8.GetBytes(TextLineEndings.ToCrLf(PeriodSummaryDocument.Original(Param)))
        });
        // A relation with each note it comes from, in the order they are cited and with their score (D17).
        foreach (var source in PeriodSummaryDocument.Sources(Param).Where(s => sources.Contains(s.NoteId)))
            summary.TraceNotesTo.Add(new TraceNoteDto { ToId = source.NoteId, TraceNoteTypeId = derivedFromId, Order = source.Order, Weight = source.Weight });

        var saved = await Service.Notes.SaveExtendedAsync(summary);
        if (!saved.IsValid)
        {
            result.AddListErrorMessage(saved.ListErrorMessage);
            return result;
        }

        // The pace of the model in a period summary, for the next estimates (D18, P6).
        var state = await KntSummaryState.ReadAsync(Service) ?? new SummaryStateDto();
        if (SummaryEstimate.Pace(Param.CharactersRead, Param.Seconds) is double pace)
            state.PeriodSecondsPer1000Characters[Param.Model] = pace;
        state.LastRunDateTime = now;
        await KntSummaryState.WriteAsync(Service, state);

        result.Entity = saved.Entity.GetSimpleDto<NoteDto>();
        return result;
    }
}

// KNote Atlas, stage 5 (K26): an extraction of knowledge ready to be read (KntExtractionSources.PrepareAsync) with the concepts given;
// nothing is written.
[KntAuthorize(EnumRoles.Staff)]
public class KntSummaryPrepareExtractionAsyncCommand : KntCommandServiceBase<ExtractionRequestDto, Result<ExtractionPreparedDto>>
{
    private readonly CancellationToken _cancellationToken;

    public KntSummaryPrepareExtractionAsyncCommand(IKntService service, ExtractionRequestDto request, CancellationToken cancellationToken)
        : base(service, request)
    {
        _cancellationToken = cancellationToken;
    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null)
            result.AddErrorMessage("The request of the extraction is required.");
        else if (ExtractionPlanRules.RequestError(Param.Request) is string error)
            result.AddErrorMessage(error);
        else if (Param.Concepts == null || !Param.Concepts.Any(c => !string.IsNullOrWhiteSpace(c?.Name)))
            result.AddErrorMessage("The concepts of the extraction are required.");
        else if (Param.From != null && Param.To != null && Param.To.Value.Date < Param.From.Value.Date)
            result.AddErrorMessage(KntNoteSelection.PeriodError);
        return result;
    }

    public override async Task<Result<ExtractionPreparedDto>> Execute()
    {
        var result = new Result<ExtractionPreparedDto>();
        result.Entity = await KntExtractionSources.PrepareAsync(Service, Param, _cancellationToken, result);
        return result;
    }
}

// An extraction of knowledge in a new note (K28, K30): of the type @KNoteExtraction (a note of KNote, not of the system: K2), in the
// folder asked for (one of the system's, or one that no longer exists: «KNote Summary»), with its request in a hidden header, the parts as
// the AI wrote them attached and locked, and a relation @DerivedFrom with each note read that still exists and is not KNote's own. No note
// read is touched (nor its date). Noted in the history as the change of who asked for it.
[KntAuthorize(EnumRoles.Staff)]
public class KntSummarySaveExtractionAsyncCommand : KntCommandServiceBase<ExtractionSaveDto, Result<NoteDto>>
{
    private const string BypassReason = "KNote Atlas: the type and the folder of the extractions of knowledge (stage 5)";

    public KntSummarySaveExtractionAsyncCommand(IKntService service, ExtractionSaveDto extraction) : base(service, extraction)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param?.Request == null)
            result.AddErrorMessage("The request of the extraction is required.");
        else if (ExtractionPlanRules.RequestError(Param.Request.Request) is string error)
            result.AddErrorMessage(error);
        else if (string.IsNullOrWhiteSpace(Param.Body))
            result.AddErrorMessage("The AI wrote nothing.");
        else if (Param.Prepared?.Notes == null || Param.Prepared.Notes.Count == 0)
            result.AddErrorMessage(ExtractionSourceRules.NoSources);
        else if (string.IsNullOrWhiteSpace(Param.Model))
            result.AddErrorMessage("The model that wrote the extraction is required.");
        return result;
    }

    public override async Task<Result<NoteDto>> Execute()
    {
        var result = new Result<NoteDto>();

        var extractionTypeId = await KntSystemNotes.EnsureNoteTypeAsync(Service, KntConst.ExtractionTag,
            "Extractions of knowledge written by KNote Atlas", BypassReason, result);
        var derivedFromId = await KntSystemNotes.EnsureTraceNoteTypeAsync(Service, KntConst.DerivedFromTraceNoteType,
            "Where a summary of KNote Atlas comes from", BypassReason, result);
        if (!result.IsValid)
            return result;

        // The notes read that still exist and are not KNote's own: the caller is not trusted.
        var classifications = await Service.Repository.Notes.GetClassificationsAsync();
        if (!classifications.IsValid)
        {
            result.AddListErrorMessage(classifications.ListErrorMessage);
            return result;
        }
        var context = await KntNoisePolicy.LoadContextAsync(Service);
        var sources = classifications.Entity
            .Where(n => !context.KNoteFolderIds.Contains(n.FolderId) && !(n.NoteTypeId is Guid t && context.KNoteNoteTypeIds.Contains(t)))
            .Select(n => n.NoteId).ToHashSet();

        // «Update» (K31, 5.2b): the note brought up to date, with its header. Its text is replaced only if it is still the one KNote wrote,
        // checked now, just before saving: what a person writes is never overwritten; else the update goes to a new note.
        NoteExtendedDto updated = null;
        ExtractionHeaderDto previous = null;
        if (Param.Request.UpdateNoteId is Guid updateId)
        {
            var old = await Service.Notes.GetExtendedAsync(updateId);
            updated = old.IsValid ? old.Entity : null;
            previous = updated?.NoteTypeId == extractionTypeId ? ExtractionDocument.ReadHeader(updated.Description) : null;
            if (previous == null)
            {
                result.AddErrorMessage(KntSummaryTexts.NotAnExtraction);
                return result;
            }
        }
        var inPlace = updated != null && ExtractionDocument.IsAsWritten(updated.Description);

        // Where it is kept: the folder of the note updated; else the folder asked for, if it still exists and is not one of the system's;
        // else «KNote Summary».
        FolderDto folder = null;
        if (updated != null)
        {
            var current = await Service.Folders.GetAsync(updated.FolderId);
            folder = current.IsValid ? current.Entity : null;
        }
        else if (Param.Request.FolderId is Guid folderId && !context.KNoteFolderIds.Contains(folderId))
        {
            var asked = await Service.Folders.GetAsync(folderId);
            folder = asked.IsValid ? asked.Entity : null;
        }
        if (folder == null)
        {
            var summaries = await KntSystemNotes.EnsureFolderAsync(Service, KntConst.SummaryFolderName, BypassReason, result);
            if (!result.IsValid)
                return result;
            var summariesDto = await Service.Folders.GetAsync(summaries.FolderId);
            if (!summariesDto.IsValid)
            {
                result.AddListErrorMessage(summariesDto.ListErrorMessage);
                return result;
            }
            folder = summariesDto.Entity;
        }

        string searchFolderPath = null;
        if (Param.Request.SearchFolderId is Guid searchFolderId)
        {
            var path = await Service.Folders.GetPathAsync(searchFolderId);
            searchFolderPath = path.IsValid ? path.Entity : null;
        }

        NoteExtendedDto extraction;
        if (inPlace)
            extraction = updated;
        else
        {
            var newNote = await Service.Notes.NewExtendedAsync(new NoteInfoDto { NoteTypeId = extractionTypeId });
            if (!newNote.IsValid)
            {
                result.AddListErrorMessage(newNote.ListErrorMessage);
                return result;
            }
            extraction = newNote.Entity;
            extraction.Tags = "";
            extraction.NoteTypeId = extractionTypeId;
            extraction.FolderId = folder.FolderId;
            extraction.FolderDto = folder;
        }

        var now = DateTime.Now;
        var topic = ExtractionDocument.Topic(Param.Request.Request);
        var update = previous == null ? null : new ExtractionDocument.UpdateOf(previous, inPlace ? null : updated.NoteNumber);
        // The topic of a note updated is left as a person may have changed it: only what KNote wrote is replaced.
        if (!inPlace)
            extraction.Topic = topic;
        extraction.Description = TextLineEndings.ToCrLf(ExtractionDocument.Build(Param, searchFolderPath, now, update));
        if (inPlace)
        {
            // What KNote wrote is replaced: its text, the original of the AI and the relations with the notes read. What a person added or
            // changed (the topic, tags, attributes, other relations and files) stays.
            foreach (var original in extraction.Resources.Where(ExtractionDocument.IsOriginal))
                original.SetIsDeleted(true);
            foreach (var trace in extraction.TraceNotesTo.Where(t => t.TraceNoteTypeId == derivedFromId))
                trace.SetIsDeleted(true);
        }
        extraction.Resources.Add(new ResourceDto
        {
            Name = $"{Guid.NewGuid()}_{PeriodSummaryRules.OriginalFileName(topic)}",
            Description = ExtractionDocument.OriginalDescription(Param.Model, now),
            DescriptionByUser = true,
            FileType = "text/markdown",
            ContentArrayBytes = Encoding.UTF8.GetBytes(TextLineEndings.ToCrLf(ExtractionDocument.Original(Param)))
        });
        // A relation with each note read, in the order they are cited and with their score.
        var read = ExtractionDocument.Sources(Param).Where(s => sources.Contains(s.NoteId)).ToList();
        foreach (var source in read)
            extraction.TraceNotesTo.Add(new TraceNoteDto { ToId = source.NoteId, TraceNoteTypeId = derivedFromId, Order = source.Order, Weight = source.Weight });
        // The update of a note a person changed comes from it too: the last one.
        if (updated != null && !inPlace)
            extraction.TraceNotesTo.Add(new TraceNoteDto { ToId = updated.NoteId, TraceNoteTypeId = derivedFromId, Order = read.Count + 1, Weight = 1 });

        var saved = await Service.Notes.SaveExtendedAsync(extraction);
        if (!saved.IsValid)
        {
            result.AddListErrorMessage(saved.ListErrorMessage);
            return result;
        }

        // The pace of the model: as a period summary (the same engine reads the notes).
        var state = await KntSummaryState.ReadAsync(Service) ?? new SummaryStateDto();
        if (SummaryEstimate.Pace(Param.CharactersRead, Param.Seconds) is double pace)
            state.PeriodSecondsPer1000Characters[Param.Model] = pace;
        state.LastRunDateTime = now;
        await KntSummaryState.WriteAsync(Service, state);

        result.Entity = saved.Entity.GetSimpleDto<NoteDto>();
        return result;
    }
}

// KNote Atlas, stage 5 (5.2b, K35): the saved extractions of the repository, the notes @KNoteExtraction with their hidden header, read
// each time: nothing else keeps the list. The newest first.
[KntAuthorize(EnumRoles.Staff)]
public class KntSummaryGetSavedExtractionsAsyncCommand : KntCommandServiceBase<Result<List<SavedExtractionDto>>>
{
    public KntSummaryGetSavedExtractionsAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<List<SavedExtractionDto>>> Execute()
    {
        var result = new Result<List<SavedExtractionDto>>(new List<SavedExtractionDto>());

        var types = await Service.NoteTypes.GetAllAsync();
        if (!types.IsValid)
        {
            result.AddListErrorMessage(types.ListErrorMessage);
            return result;
        }
        // Without the type, nothing was extracted yet (it is created by the first extraction).
        var type = (types.Entity ?? new()).Where(t => t.Name == KntConst.ExtractionTag).OrderBy(t => t.NoteTypeId).FirstOrDefault();
        if (type == null)
            return result;

        var notes = await Service.Notes.GetFilterAsync(new NotesFilterDto { NoteTypeId = type.NoteTypeId });
        if (!notes.IsValid)
        {
            result.AddListErrorMessage(notes.ListErrorMessage);
            return result;
        }

        result.Entity = (notes.Entity ?? new())
            .Select(n =>
            {
                var header = ExtractionDocument.ReadHeader(n.Description);
                return new SavedExtractionDto
                {
                    NoteId = n.NoteId, NoteNumber = n.NoteNumber, Topic = n.Topic, FolderId = n.FolderId,
                    ModificationDateTime = n.ModificationDateTime, Header = header,
                    IsAsWritten = header != null && ExtractionDocument.IsAsWritten(n.Description)
                };
            })
            .OrderByDescending(e => e.Date).ThenByDescending(e => e.NoteNumber)
            .ToList();
        return result;
    }
}

// The texts of the commands of the summaries, common to both apps.
public static class KntSummaryTexts
{
    public const string NotADocument = "It is not a document KNote reads (PDF, DOCX, ODT, TXT or MD).";
    public const string NoText = "The document has no text to summarize: if it is scanned, transcribe its pages first.";
    public const string DocumentChanged = "The document was replaced while it was being processed: nothing was saved.";
    public const string LanguageRequired = "The language of the translation is required.";
    public const string TranslationChanged = "The translation is not where it was left (its note or its document changed): start it again.";
    public const string NotAnExtraction = "It is not an extraction of knowledge with its header: it can't be updated.";

    public static string ReadError(EnumDocumentReadOutcome outcome) => outcome switch
    {
        EnumDocumentReadOutcome.Read => null,
        EnumDocumentReadOutcome.Unreadable => AiDocumentRules.UnreadableMessage,
        EnumDocumentReadOutcome.NoReader => "This installation can't read documents.",
        EnumDocumentReadOutcome.NotAvailable => AiDocumentRules.FileNotAvailableMessage,
        EnumDocumentReadOutcome.Changed => "Its file was replaced while it was being read: try again.",
        _ => NotADocument
    };
}

// KNote Atlas, stage 3b (3b.4, B16, B20): the scheduled summaries of the repository, with where each one is and the model that will make
// them (the person in charge: they carry email addresses).
[KntAuthorize(EnumRoles.ProjectManager)]
public class KntSummaryGetScheduledSummariesAsyncCommand : KntCommandServiceBase<Result<ScheduledSummariesInfoDto>>
{
    public KntSummaryGetScheduledSummariesAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<ScheduledSummariesInfoDto>> Execute()
    {
        var schedules = await KntScheduledSummaries.ReadAsync(Service);
        foreach (var schedule in schedules.Schedules)
            schedule.FolderPath = await KntHistory.FolderPathAsync(Service, schedule.FolderId);
        var (state, _) = await KntScheduledSummaries.ReadStateAsync(Service);
        var models = await Repository.SystemValues.GetAsync(KntConst.AiScope, KntConst.AiLlmModelKey);
        return new Result<ScheduledSummariesInfoDto>(new ScheduledSummariesInfoDto
        {
            Schedules = schedules.Schedules,
            States = state.Schedules.Where(s => schedules.Schedules.Any(x => x.ScheduleId == s.ScheduleId)).ToList(),
            LlmModel = models.IsValid && !string.IsNullOrWhiteSpace(models.Entity?.Value) ? models.Entity.Value.Trim() : null
        });
    }
}

// The scheduled summaries kept (B16): validated, each one with its id and its start (Since: now if it is new or its day or time changed,
// so a new time starts at its next occurrence), without the state of the deleted ones, and noted with their values. It gives what was kept.
[KntAuthorize(EnumRoles.ProjectManager)]
public class KntSummarySaveScheduledSummariesAsyncCommand : KntCommandServiceBase<ScheduledSummariesDto, Result<ScheduledSummariesDto>>
{
    private readonly DateTime? _now;

    public KntSummarySaveScheduledSummariesAsyncCommand(IKntService service, ScheduledSummariesDto schedules, DateTime? now = null)
        : base(service, schedules)
    {
        _now = now;
    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null)
            result.AddErrorMessage("The schedules are not valid.");
        else
            foreach (var error in ScheduledSummaryRules.Errors(Param))
                result.AddErrorMessage(error);
        return result;
    }

    public override async Task<Result<ScheduledSummariesDto>> Execute()
    {
        var result = new Result<ScheduledSummariesDto>();
        var now = _now ?? DateTime.Now;
        var before = await KntScheduledSummaries.ReadAsync(Service);
        var folders = ((await Repository.Folders.GetAllAsync()).Entity ?? new()).Select(f => f.FolderId).ToHashSet();

        var schedules = new ScheduledSummariesDto();
        foreach (var given in Param.Schedules)
        {
            var schedule = ScheduledSummaryRules.Normalized(given);
            if (schedule.ScheduleId == Guid.Empty)
                schedule.ScheduleId = Guid.NewGuid();
            if (schedule.FolderId is Guid folder && !folders.Contains(folder))
            {
                result.AddErrorMessage($"«{schedule.Name}»: its folder no longer exists.");
                return result;
            }
            var stored = before.Schedules.FirstOrDefault(s => s.ScheduleId == schedule.ScheduleId);
            schedule.Since = ScheduledSummaryRules.TimingChanged(stored, schedule) ? now : stored.Since;
            schedule.FolderPath = null;
            schedules.Schedules.Add(schedule);
        }

        var written = await KntScheduledSummaries.WriteAsync(Service, schedules);
        if (!written.IsValid)
        {
            result.AddListErrorMessage(written.ListErrorMessage);
            return result;
        }

        // The state of the deleted ones, away (it is not noted). A failure here does not fail the save: their state is not shown.
        var ids = schedules.Schedules.Select(s => s.ScheduleId).ToHashSet();
        await KntScheduledSummaries.UpdateStateAsync(Service, state => state.Schedules.RemoveAll(s => !ids.Contains(s.ScheduleId)) > 0);

        // Its history, with the values (the addresses too: B16).
        var attributes = (await Repository.KAttributes.GetAllAsync()).Entity ?? new();
        var paths = new Dictionary<Guid, string>();
        foreach (var id in before.Schedules.Concat(schedules.Schedules).Where(s => s.FolderId != null).Select(s => s.FolderId.Value).Distinct())
            paths[id] = await KntHistory.FolderPathAsync(Service, id);
        await KntHistory.NoteStructureAsync(Service, HistoryEntities.SystemValue,
            HistoryRules.SettingId(KntConst.AiScope, KntConst.AiScheduledSummariesKey), KntHistory.ScheduledSummariesTitle,
            StructureChangeDescriber.ScheduledSummaries(before, schedules, id => paths.TryGetValue(id, out var path) ? path : null,
                id => attributes.FirstOrDefault(a => a.KAttributeId == id)?.Name));

        foreach (var schedule in schedules.Schedules)
            schedule.FolderPath = schedule.FolderId is Guid folder && paths.TryGetValue(folder, out var path) ? path : null;
        result.Entity = schedules;
        return result;
    }
}

// «Run now» (B20): the schedule is marked due with its last period (whatever was done; turned off too), for the job to make it at its
// next run (who asks for it then nudges the engine of the installation). It gives a notice when it will not be made at once here: the
// job is off, the repository has no recommended LLM, or another installation keeps the job (it makes it at its next run); null otherwise.
[KntAuthorize(EnumRoles.ProjectManager)]
public class KntSummaryRunScheduledSummaryNowAsyncCommand : KntCommandServiceBase<Guid, Result<string>>
{
    public KntSummaryRunScheduledSummaryNowAsyncCommand(IKntService service, Guid scheduleId) : base(service, scheduleId)
    {

    }

    public override async Task<Result<string>> Execute()
    {
        var result = new Result<string>();
        var schedules = await KntScheduledSummaries.ReadAsync(Service);
        if (!schedules.Schedules.Any(s => s.ScheduleId == Param))
        {
            result.AddErrorMessage("The schedule no longer exists.");
            return result;
        }

        var marked = await KntScheduledSummaries.UpdateStateAsync(Service, state =>
        {
            var schedule = ScheduledSummaryRules.Copy(ScheduledSummaryRules.StateOf(state, Param)) ?? new ScheduledSummaryStateDto { ScheduleId = Param };
            schedule.RunNowRequested = true;
            KntScheduledSummaries.Put(state, schedule);
            return true;
        });
        if (!marked)
        {
            result.AddErrorMessage("The schedule could not be marked to run now: try again.");
            return result;
        }

        var settings = (await Jobs.KntJobsState.ReadSettingsAsync(Service)).For(Jobs.ScheduledSummaries.JobKind, Jobs.ScheduledSummaries.Defaults);
        var model = await Repository.SystemValues.GetAsync(KntConst.AiScope, KntConst.AiLlmModelKey);
        var keeper = await Jobs.KntJobsState.KeeperAsync(Service, Jobs.ScheduledSummaries.JobKind, Jobs.ScheduledSummaries.Defaults);
        var mine = Service.JobHost?.InstallationId;
        result.Entity =
            !settings.Enabled ? $"The job «{JobTexts.KindName(Jobs.ScheduledSummaries.JobKind)}» is turned off in this repository " +
                "(Background jobs › Scheduled): it is made when the job is turned on."
            : !model.IsValid || string.IsNullOrWhiteSpace(model.Entity?.Value) ? $"{JobTexts.NoRecommendedLlm}: it is made when it has one."
            : keeper != null && !string.Equals(keeper.InstallationId, mine, StringComparison.OrdinalIgnoreCase)
                ? $"It is made by {JobTexts.Maintainer(keeper, mine)} at its next run, within {Jobs.ScheduledSummaries.EveryMinutes} minutes."
            : null;
        return result;
    }
}

// The job of the scheduled summaries (B17) takes the next due one: its state with this attempt counted (a conditional update: two
// installations never take the same one). Only with the job on and its lease here. Null: nothing is due.
[KntAuthorize(EnumRoles.Staff)]
public class KntSummaryTakeScheduledSummaryAsyncCommand : KntCommandServiceBase<DateTime, Result<ScheduledSummaryRunDto>>
{
    public KntSummaryTakeScheduledSummaryAsyncCommand(IKntService service, DateTime now) : base(service, now)
    {

    }

    public override async Task<Result<ScheduledSummaryRunDto>> Execute()
    {
        var result = new Result<ScheduledSummaryRunDto>();
        if (await Jobs.ScheduledSummaries.CannotMaintainAsync(Service) is string reason)
        {
            result.AddErrorMessage(reason);
            return result;
        }

        var schedules = await KntScheduledSummaries.ReadAsync(Service);
        if (schedules.Schedules.Count == 0)
            return result;
        ScheduledSummaryRunDto run = null;
        await KntScheduledSummaries.UpdateStateAsync(Service, state =>
        {
            run = null;
            var due = ScheduledSummaryRules.AllDue(schedules, state, Param);
            if (due.Count == 0)
                return false;
            var first = due[0];
            var started = ScheduledSummaryRules.Started(ScheduledSummaryRules.StateOf(state, first.Schedule.ScheduleId), first, Param);
            KntScheduledSummaries.Put(state, started);
            run = new ScheduledSummaryRunDto
            {
                Schedule = first.Schedule, From = first.From, To = first.To, RunNow = first.RunNow,
                State = ScheduledSummaryRules.Copy(started), MoreDue = due.Count - 1
            };
            return true;
        });
        result.Entity = run;
        return result;
    }
}

// How a scheduled summary ended (B17, B19), written by its job: its state in place of the one it had (if the schedule still exists). Only
// with the job on and its lease here. It gives how many are still due.
[KntAuthorize(EnumRoles.Staff)]
public class KntSummarySaveScheduledSummaryRunAsyncCommand : KntCommandServiceBase<(ScheduledSummaryStateDto State, DateTime Now), Result<int>>
{
    public KntSummarySaveScheduledSummaryRunAsyncCommand(IKntService service, ScheduledSummaryStateDto state, DateTime now)
        : base(service, (state, now))
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param.State == null || Param.State.ScheduleId == Guid.Empty)
            result.AddErrorMessage("The run is not valid.");
        return result;
    }

    public override async Task<Result<int>> Execute()
    {
        var result = new Result<int>();
        if (await Jobs.ScheduledSummaries.CannotMaintainAsync(Service) is string reason)
        {
            result.AddErrorMessage(reason);
            return result;
        }

        var schedules = await KntScheduledSummaries.ReadAsync(Service);
        var exists = schedules.Schedules.Any(s => s.ScheduleId == Param.State.ScheduleId);
        var due = 0;
        var written = await KntScheduledSummaries.UpdateStateAsync(Service, state =>
        {
            if (exists)
            {
                // «Run now» asked again while it was being made: it is kept.
                var current = ScheduledSummaryRules.StateOf(state, Param.State.ScheduleId);
                var finished = ScheduledSummaryRules.Copy(Param.State);
                finished.RunNowRequested |= current?.RunNowRequested == true;
                KntScheduledSummaries.Put(state, finished);
            }
            due = ScheduledSummaryRules.AllDue(schedules, state, Param.Now).Count;
            return exists;
        });
        if (exists && !written)
        {
            result.AddErrorMessage("The result of the scheduled summary could not be kept.");
            return result;
        }
        result.Entity = due;
        return result;
    }
}
