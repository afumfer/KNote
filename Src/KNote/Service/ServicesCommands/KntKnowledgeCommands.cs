using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;

namespace KNote.Service.ServicesCommands;

// The knowledge base of KNote Atlas (stage 5, K1-K8, K15, K36): its settings, its cards, creating one and writing it («Write now»). The
// cards are notes of KNote (K2); what KNote writes in them is noted in the history with its origin (K6); «People's notes» is only of the
// people (K7) and a card a person edited is not rewritten unless a person asks for «Rewrite».

[KntAuthorize(EnumRoles.Guest)]
public class KntKnowledgeGetSettingsAsyncCommand : KntCommandServiceBase<Result<KnowledgeSettingsDto>>
{
    public KntKnowledgeGetSettingsAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<KnowledgeSettingsDto>> Execute() =>
        new Result<KnowledgeSettingsDto>(await KntKnowledgeNotes.ReadSettingsAsync(Service));
}

// The settings (K36): validated, kept and noted with their values.
[KntAuthorize(EnumRoles.ProjectManager)]
public class KntKnowledgeSaveSettingsAsyncCommand : KntCommandServiceBase<KnowledgeSettingsDto, Result<KnowledgeSettingsDto>>
{
    public KntKnowledgeSaveSettingsAsyncCommand(IKntService service, KnowledgeSettingsDto settings) : base(service, settings)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        foreach (var error in KnowledgeRules.SettingsErrors(Param))
            result.AddErrorMessage(error);
        return result;
    }

    public override async Task<Result<KnowledgeSettingsDto>> Execute()
    {
        var result = new Result<KnowledgeSettingsDto>();
        var before = await KntKnowledgeNotes.ReadSettingsAsync(Service);
        var settings = KnowledgeRules.Normalized(Param);
        var written = await KntKnowledgeNotes.WriteSettingsAsync(Service, settings);
        if (!written.IsValid)
        {
            result.AddListErrorMessage(written.ListErrorMessage);
            return result;
        }
        await KntHistory.NoteStructureAsync(Service, HistoryEntities.SystemValue, HistoryRules.SettingId(KntConst.AiScope, KntConst.AiKnowledgeSettingsKey),
            KntHistory.KnowledgeSettingsTitle, StructureChangeDescriber.KnowledgeSettings(before, settings));
        result.Entity = settings;
        return result;
    }
}

// The cards of the base, as they are now (none before the first one: nothing is created by reading).
[KntAuthorize(EnumRoles.Guest)]
public class KntKnowledgeGetCardsAsyncCommand : KntCommandServiceBase<Result<List<KnowledgeCardInfoDto>>>
{
    public KntKnowledgeGetCardsAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<List<KnowledgeCardInfoDto>>> Execute()
    {
        var result = new Result<List<KnowledgeCardInfoDto>>();
        result.Entity = (await KntKnowledgeNotes.GetCardsAsync(Service, result))
            .OrderBy(c => GlossaryTable.Normalize(c.Name), StringComparer.Ordinal).ThenBy(c => c.NoteNumber).ToList();
        return result;
    }
}

// A new card (K1, K8), empty: its name unique among the cards, its classes as the profile writes them (the ones not in the list of the
// attribute added to it), Active, in the folder of the cards; the catalog written again. Writing it is «Write now» (K15).
[KntAuthorize(EnumRoles.ProjectManager)]
public class KntKnowledgeCreateCardAsyncCommand : KntCommandServiceBase<KnowledgeCardNewDto, Result<NoteDto>>
{
    public KntKnowledgeCreateCardAsyncCommand(IKntService service, KnowledgeCardNewDto card) : base(service, card)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (KnowledgeRules.NameError(Param?.Name, null) is string error)
            result.AddErrorMessage(error);
        return result;
    }

    public override async Task<Result<NoteDto>> Execute()
    {
        var result = new Result<NoteDto>();
        var profile = await KntKnowledgeNotes.ProfileClassesAsync(Service);
        var classes = KnowledgeClasses.AsInProfile(Param.Classes, profile);
        var structure = await KntKnowledgeNotes.EnsureAsync(Service, result, classes);
        if (!result.IsValid)
            return result;

        var cards = await KntKnowledgeNotes.GetCardsAsync(Service, result);
        if (!result.IsValid)
            return result;
        if (KnowledgeRules.NameError(Param.Name, cards) is string error)
        {
            result.AddErrorMessage(error);
            return result;
        }

        // The notes to start from that exist and are not KNote's own.
        var start = new List<Guid>();
        if (Param.StartNoteIds?.Count > 0)
        {
            var classifications = await Repository.Notes.GetClassificationsAsync();
            var context = await KntNoisePolicy.LoadContextAsync(Service);
            var usable = (classifications.Entity ?? new())
                .Where(n => !context.KNoteFolderIds.Contains(n.FolderId) && !(n.NoteTypeId is Guid t && context.KNoteNoteTypeIds.Contains(t)))
                .Select(n => n.NoteId).ToHashSet();
            start = Param.StartNoteIds.Distinct().Where(usable.Contains).ToList();
        }

        var created = await Service.Notes.NewAsync(new NoteInfoDto { NoteTypeId = structure.CardTypeId });
        if (!created.IsValid)
        {
            result.AddListErrorMessage(created.ListErrorMessage);
            return result;
        }
        var note = created.Entity;
        note.Topic = KnowledgeRules.Name(Param.Name);
        note.Description = TextLineEndings.ToCrLf(KnowledgeCard.New(Param.Name, start));
        note.NoteTypeId = structure.CardTypeId;
        note.FolderId = structure.Folder.FolderId;
        note.Tags ??= "";
        foreach (var attribute in note.KAttributesDto ?? new List<NoteKAttributeDto>())
        {
            if (attribute.KAttributeId == structure.ClassesId)
                attribute.Value = TagsValueRules.Join(classes);
            else if (attribute.KAttributeId == structure.StateId)
                attribute.Value = KntConst.KnowledgeActive;
        }
        var saved = await Service.Notes.SaveAsync(note);
        if (!saved.IsValid)
        {
            result.AddListErrorMessage(saved.ListErrorMessage);
            return result;
        }

        await KntKnowledgeNotes.WriteCatalogAsync(Service, structure, DateTime.Now);
        result.Entity = saved.Entity;
        return result;
    }
}

// A card ready to be written (K4, K26), without the AI: its sources searched as an extraction with one concept, its name, with the
// variants of the glossary as keywords and the notes it starts from; at most the sources of the settings. A card a person edited is
// only written again with «Rewrite» (K7); an archived one is not written (K19).
[KntAuthorize(EnumRoles.ProjectManager)]
public class KntKnowledgePrepareCardAsyncCommand : KntCommandServiceBase<KnowledgeCardRequestDto, Result<KnowledgeCardPreparedDto>>
{
    private readonly CancellationToken _cancellationToken;

    public KntKnowledgePrepareCardAsyncCommand(IKntService service, KnowledgeCardRequestDto request, CancellationToken cancellationToken)
        : base(service, request)
    {
        _cancellationToken = cancellationToken;
    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null || Param.NoteId == Guid.Empty)
            result.AddErrorMessage("The card to write is required.");
        return result;
    }

    public override async Task<Result<KnowledgeCardPreparedDto>> Execute()
    {
        var result = new Result<KnowledgeCardPreparedDto>();
        var note = await KntKnowledgeCommandsCommon.GetCardAsync(Service, Param.NoteId, result);
        if (note == null)
            return result;
        var card = KntKnowledgeNotes.Info(note);
        if (KntKnowledgeCommandsCommon.CannotWrite(card, Param.Rewrite) is string error)
        {
            result.AddErrorMessage(error);
            return result;
        }

        var settings = await KntKnowledgeNotes.ReadSettingsAsync(Service);
        card.Classes = KnowledgeClasses.AsInProfile(card.Classes, await KntKnowledgeNotes.ProfileClassesAsync(Service));
        var terms = await Service.AtlasContext.FindGlossaryTermsAsync(new List<string> { card.Name });
        var name = KnowledgeRules.Name(card.Name);
        var concepts = ExtractionPlanRules.WithGlossary(
            new List<ExtractionConceptDto> { new() { Name = name, Phrases = { name }, Keywords = { name } } },
            terms.IsValid ? terms.Entity ?? new List<GlossaryTermDto>() : new List<GlossaryTermDto>());
        var request = new ExtractionRequestDto { Request = name, Concepts = concepts };
        var sources = await KntExtractionSources.PrepareAsync(Service, request, _cancellationToken, result, settings.MaxSources,
            card.Header?.StartNoteIds, concepts.SelectMany(c => c.Keywords.Concat(c.Phrases)).Distinct().ToList());
        if (!result.IsValid)
            return result;

        result.Entity = new KnowledgeCardPreparedDto
        {
            Card = card,
            Settings = settings,
            PeopleNotes = KnowledgeCard.PeopleNotesText(note.Description),
            Sources = sources
        };
        return result;
    }
}

// A card written by the AI saved (K4-K7): its text (KnowledgeCard.Build) with «People's notes» as it is now, «Related» calculated by
// KNote; its relations @DerivedFrom with the notes read replaced (the ones of the people stay, and its topic, classes and files); noted in
// the history as KNote's (K6). Checked again now: a card a person edited meanwhile is not rewritten unless «Rewrite». The catalog written
// again and the pace of the model kept.
[KntAuthorize(EnumRoles.ProjectManager)]
public class KntKnowledgeSaveCardAsyncCommand : KntCommandServiceBase<KnowledgeCardSaveDto, Result<NoteDto>>
{
    public KntKnowledgeSaveCardAsyncCommand(IKntService service, KnowledgeCardSaveDto card) : base(service, card)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param?.Request == null || Param.Request.NoteId == Guid.Empty)
            result.AddErrorMessage("The card to write is required.");
        else if (string.IsNullOrWhiteSpace(Param.CurrentState) && string.IsNullOrWhiteSpace(Param.Facts))
            result.AddErrorMessage("The AI wrote nothing.");
        else if (Param.Prepared?.Sources?.Notes == null || Param.Prepared.Sources.Notes.Count == 0)
            result.AddErrorMessage(KntKnowledgeTexts.NoSources);
        else if (string.IsNullOrWhiteSpace(Param.Model))
            result.AddErrorMessage("The model that wrote the card is required.");
        return result;
    }

    public override async Task<Result<NoteDto>> Execute()
    {
        var result = new Result<NoteDto>();
        var structure = await KntKnowledgeNotes.EnsureAsync(Service, result);
        if (!result.IsValid)
            return result;

        var resNote = await Service.Notes.GetExtendedAsync(Param.Request.NoteId);
        var note = resNote.IsValid ? resNote.Entity : null;
        if (note == null || note.NoteTypeId != structure.CardTypeId)
        {
            result.AddErrorMessage(KntKnowledgeTexts.NotACard);
            return result;
        }
        var card = KntKnowledgeNotes.Info(note);
        if (KntKnowledgeCommandsCommon.CannotWrite(card, Param.Request.Rewrite) is string error)
        {
            result.AddErrorMessage(error);
            return result;
        }

        // The notes read that still exist and are not KNote's own: the caller is not trusted.
        var classifications = await Repository.Notes.GetClassificationsAsync();
        if (!classifications.IsValid)
        {
            result.AddListErrorMessage(classifications.ListErrorMessage);
            return result;
        }
        var context = await KntNoisePolicy.LoadContextAsync(Service);
        var usable = classifications.Entity
            .Where(n => !context.KNoteFolderIds.Contains(n.FolderId) && !(n.NoteTypeId is Guid t && context.KNoteNoteTypeIds.Contains(t)))
            .Select(n => n.NoteId).ToHashSet();
        var prepared = Param.Prepared;
        prepared.Sources.Notes = prepared.Sources.Notes.Where(n => usable.Contains(n.NoteId)).ToList();
        if (prepared.Sources.Notes.Count == 0)
        {
            result.AddErrorMessage(KntKnowledgeTexts.NoSources);
            return result;
        }
        prepared.Card = card;

        var cards = await KntKnowledgeNotes.GetCardsAsync(Service, result);
        if (!result.IsValid)
            return result;
        var related = KnowledgeCard.RelatedOf(note.NoteId, prepared.Sources.Notes.Select(n => n.NoteId), cards);
        var classes = KnowledgeClasses.AsInProfile(card.Classes, await KntKnowledgeNotes.ProfileClassesAsync(Service));

        var now = DateTime.Now;
        note.Description = TextLineEndings.ToCrLf(KnowledgeCard.Build(Param, now, KnowledgeCard.PeopleNotes(note.Description), related, classes, card.Header));
        foreach (var trace in note.TraceNotesTo.Where(t => t.TraceNoteTypeId == structure.DerivedFromId))
            trace.SetIsDeleted(true);
        var scores = (prepared.Sources.Sources ?? new List<ExtractionSourceDto>()).GroupBy(s => s.NoteId).ToDictionary(g => g.Key, g => g.First().Score);
        var order = 0;
        foreach (var read in prepared.Sources.Notes)
            note.TraceNotesTo.Add(new TraceNoteDto
            {
                ToId = read.NoteId, TraceNoteTypeId = structure.DerivedFromId, Order = ++order, Weight = scores.GetValueOrDefault(read.NoteId, 1)
            });

        Result<NoteExtendedDto> saved;
        using (KntHistoryOrigin.Begin(EnumHistoryOrigin.KNote))
            saved = await Service.Notes.SaveExtendedAsync(note);
        if (!saved.IsValid)
        {
            result.AddListErrorMessage(saved.ListErrorMessage);
            return result;
        }

        // The pace of the model: as an extraction (the same engine reads the notes).
        var state = await KntSummaryState.ReadAsync(Service) ?? new SummaryStateDto();
        if (SummaryEstimate.Pace(Param.CharactersRead, Param.Seconds) is double pace)
            state.PeriodSecondsPer1000Characters[Param.Model] = pace;
        state.LastRunDateTime = now;
        await KntSummaryState.WriteAsync(Service, state);

        await KntKnowledgeNotes.WriteCatalogAsync(Service, structure, now);
        result.Entity = saved.Entity.GetSimpleDto<NoteDto>();
        return result;
    }
}

internal static class KntKnowledgeCommandsCommon
{
    // The note of a card, only if it is one.
    public static async Task<NoteDto> GetCardAsync(IKntService service, Guid noteId, ResultBase result)
    {
        var types = await service.NoteTypes.GetAllAsync();
        var cardType = (types.Entity ?? new()).Where(t => t.Name == KntConst.KnowledgeCardTag).OrderBy(t => t.NoteTypeId).FirstOrDefault();
        var note = cardType == null ? null : await service.Notes.GetAsync(noteId);
        if (note?.IsValid != true || note.Entity?.NoteTypeId != cardType.NoteTypeId)
        {
            result.AddErrorMessage(KntKnowledgeTexts.NotACard);
            return null;
        }
        return note.Entity;
    }

    // Why a card can't be written now, or null.
    public static string CannotWrite(KnowledgeCardInfoDto card, bool rewrite) =>
        card.IsArchived ? KntKnowledgeTexts.Archived(card.Name)
        : card.EditedByHand && !rewrite ? KntKnowledgeTexts.EditedByHand(card.Name)
        : null;
}

/// <summary>The texts of the commands of the knowledge base, common to both apps.</summary>
public static class KntKnowledgeTexts
{
    public const string NotACard = "It is not a card of the knowledge base.";
    public const string NoSources = "No note talks about the subject of the card: change its name, or give it notes to start from.";

    public static string EditedByHand(string name) =>
        $"«{name}» was edited by hand: KNote doesn't write it again by itself. «Rewrite» does (its version before stays in its history), " +
        "or write in «People's notes», which KNote never changes.";

    public static string Archived(string name) => $"«{name}» is archived: it is not written again.";
}
