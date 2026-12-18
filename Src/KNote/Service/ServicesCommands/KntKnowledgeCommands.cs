using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;
using Microsoft.Extensions.Logging;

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

// The sources of a card changed or deleted since it was written (stage 6, L4): by their date of modification, without comparing what they
// say (the maintenance does it). A card not written yet has none.
[KntAuthorize(EnumRoles.Guest)]
public class KntKnowledgeGetCardSourcesAsyncCommand : KntCommandServiceBase<Guid, Result<KnowledgeCardSourcesDto>>
{
    public KntKnowledgeGetCardSourcesAsyncCommand(IKntService service, Guid noteId) : base(service, noteId)
    {

    }

    public override async Task<Result<KnowledgeCardSourcesDto>> Execute()
    {
        var result = new Result<KnowledgeCardSourcesDto>();
        var note = await KntKnowledgeCommandsCommon.GetCardAsync(Service, Param, result);
        if (note == null)
            return result;

        var card = KnowledgeCard.Info(note);
        result.Entity = new KnowledgeCardSourcesDto();
        if (!card.IsWritten || card.Sources == 0)
            return result;
        var sources = await KntExtractionSources.SourcesAsync(Service, card.Header.Sources.Select(s => s.NoteId).Distinct(), result);
        if (sources == null)
            return result;
        var changed = KnowledgeMaintenanceRules.Candidates(card, null, sources.ToDictionary(s => s.Key, s => s.Value.ModificationDateTime)).ToHashSet();
        foreach (var source in card.Header.Sources)
        {
            if (!sources.TryGetValue(source.NoteId, out var now))
                result.Entity.Deleted.Add(source.NoteNumber);
            else if (changed.Contains(source.NoteId))
                result.Entity.Changed.Add(now.NoteNumber);
        }
        return result;
    }
}

// The section «Knowledge base» (5.4): the cards by name, the classes of the profile, the settings and the note of the catalog (none
// before the first card: nothing is created by reading).
[KntAuthorize(EnumRoles.Guest)]
public class KntKnowledgeGetBaseAsyncCommand : KntCommandServiceBase<Result<KnowledgeBaseDto>>
{
    public KntKnowledgeGetBaseAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<KnowledgeBaseDto>> Execute()
    {
        var result = new Result<KnowledgeBaseDto>();
        var cards = (await KntKnowledgeNotes.GetCardsAsync(Service, result))
            .OrderBy(c => GlossaryTable.Normalize(c.Name), StringComparer.Ordinal).ThenBy(c => c.NoteNumber).ToList();
        if (!result.IsValid)
            return result;
        var catalog = (await KntAtlasNotes.FindAsync(Service, KntConst.KnowledgeCatalogTag, result)).OrderBy(n => n.NoteNumber).FirstOrDefault();
        if (!result.IsValid)
            return result;
        result.Entity = new KnowledgeBaseDto
        {
            Cards = cards,
            ProfileClasses = await KntKnowledgeNotes.ProfileClassesAsync(Service),
            Settings = await KntKnowledgeNotes.ReadSettingsAsync(Service),
            CatalogNoteId = catalog?.NoteId,
            CatalogNoteNumber = catalog?.NoteNumber
        };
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

        // The notes to start from that exist and are not KNote's own; the ones given by their numbers (a person, 5.4) must be so.
        var start = new List<Guid>();
        if (Param.StartNoteIds?.Count > 0 || Param.StartNoteNumbers?.Count > 0)
        {
            var classifications = await Repository.Notes.GetClassificationsAsync();
            var context = await KntNoisePolicy.LoadContextAsync(Service);
            var usable = (classifications.Entity ?? new())
                .Where(n => !context.KNoteFolderIds.Contains(n.FolderId) && !(n.NoteTypeId is Guid t && context.KNoteNoteTypeIds.Contains(t)))
                .ToList();
            var ids = usable.Select(n => n.NoteId).ToHashSet();
            start = (Param.StartNoteIds ?? new()).Distinct().Where(ids.Contains).ToList();
            foreach (var number in (Param.StartNoteNumbers ?? new()).Distinct())
            {
                var found = usable.FirstOrDefault(n => n.NoteNumber == number);
                if (found == null)
                {
                    result.AddErrorMessage(KntKnowledgeTexts.NoStartNote(number));
                    return result;
                }
                if (!start.Contains(found.NoteId))
                    start.Add(found.NoteId);
            }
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
        // A candidate of that name (K9) has its card now.
        if (!await KntKnowledgeCandidates.RemoveAsync(Service, KnowledgeCandidateRules.Key(Param.Name)))
            Service.Logger?.LogWarning("KNote Atlas: the candidate «{card}» could not be taken out of the list.", Param.Name);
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
        var readDate = DateTime.Now;
        var note = await KntKnowledgeCommandsCommon.GetCardAsync(Service, Param.NoteId, result);
        if (note == null)
            return result;
        var card = KnowledgeCard.Info(note);
        if (KntKnowledgeCommandsCommon.CannotWrite(card, Param.Rewrite) is string error)
        {
            result.AddErrorMessage(error);
            return result;
        }

        var settings = await KntKnowledgeNotes.ReadSettingsAsync(Service);
        card.Classes = KnowledgeClasses.AsInProfile(card.Classes, await KntKnowledgeNotes.ProfileClassesAsync(Service));

        // K17: a written card is brought up to date by parts, unless «Rewrite» or Whole (or KntKnowledgeUpdate says it is written whole).
        if (!Param.Rewrite && !Param.Whole)
        {
            var byParts = await KntKnowledgeUpdate.PrepareAsync(Service, note, card, settings, _cancellationToken, result);
            if (!result.IsValid || byParts != null)
            {
                if (result.IsValid)
                {
                    byParts.ReadDate = readDate;
                    byParts.KnownTerms = await KntGlossaryProposals.KnownTermsAsync(Service, byParts.Sources.Notes);
                }
                result.Entity = byParts;
                return result;
            }
        }

        var sources = await KntKnowledgeCommandsCommon.SearchAsync(Service, card, settings, _cancellationToken, result);
        if (!result.IsValid)
            return result;

        result.Entity = new KnowledgeCardPreparedDto
        {
            Card = card,
            Settings = settings,
            PeopleNotes = KnowledgeCard.PeopleNotesText(note.Description),
            Sources = sources,
            ReadDate = readDate,
            KnownTerms = await KntGlossaryProposals.KnownTermsAsync(Service, sources.Notes)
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
        else if (Param.Prepared?.Sources?.Notes == null
            || (Param.Prepared.Sources.Notes.Count == 0 && !(Param.Prepared.Update?.Unchanged?.Count > 0)))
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

        // What takes time, before reading the card: what a person saved in it up to now stays.
        var usable = await KntKnowledgeCommandsCommon.UsableNotesAsync(Service, result);
        if (usable == null)
            return result;
        var cards = await KntKnowledgeNotes.GetCardsAsync(Service, result);
        if (!result.IsValid)
            return result;
        var profileClasses = await KntKnowledgeNotes.ProfileClassesAsync(Service);

        var resNote = await Service.Notes.GetExtendedAsync(Param.Request.NoteId);
        var note = resNote.IsValid ? resNote.Entity : null;
        if (note == null || note.NoteTypeId != structure.CardTypeId)
        {
            result.AddErrorMessage(KntKnowledgeTexts.NotACard);
            return result;
        }
        var card = KnowledgeCard.Info(note);
        if (KntKnowledgeCommandsCommon.CannotWrite(card, Param.Request.Rewrite) is string error)
        {
            result.AddErrorMessage(error);
            return result;
        }

        // The notes read that still exist and are not KNote's own: the caller is not trusted.
        var prepared = Param.Prepared;
        var update = prepared.Update;
        if (update != null && card.Header?.Date != update.Since)
        {
            result.AddErrorMessage(KntKnowledgeTexts.WrittenMeanwhile(card.Name));
            return result;
        }
        prepared.Sources.Notes = prepared.Sources.Notes.Where(n => usable.Contains(n.NoteId)).ToList();
        if (update != null)
            update.Unchanged = (update.Unchanged ?? new List<ExtractionHeaderSourceDto>()).Where(s => usable.Contains(s.NoteId)).ToList();
        if (prepared.Sources.Notes.Count == 0 && !(update?.Unchanged.Count > 0))
        {
            result.AddErrorMessage(KntKnowledgeTexts.NoSources);
            return result;
        }
        // The notes added (5.5c) it was prepared with are read now; the ones added meanwhile wait for the next writing.
        var taken = (prepared.Card?.Header?.PendingNoteIds ?? new List<Guid>()).ToHashSet();
        if (card.Header != null)
            card.Header.PendingNoteIds = (card.Header.PendingNoteIds ?? new List<Guid>()).Where(id => !taken.Contains(id)).ToList();
        prepared.Card = card;

        // Its sources: the ones read and, brought up to date by parts, the ones unchanged.
        var sourceIds = (update?.Unchanged.Select(s => s.NoteId) ?? Enumerable.Empty<Guid>()).Concat(prepared.Sources.Notes.Select(n => n.NoteId)).Distinct().ToList();
        var related = KnowledgeCard.RelatedOf(note.NoteId, sourceIds, cards);
        var classes = KnowledgeClasses.AsInProfile(card.Classes, profileClasses);

        var now = DateTime.Now;
        note.Description = TextLineEndings.ToCrLf(KnowledgeCard.Build(Param, now, KnowledgeCard.PeopleNotes(note.Description), related, classes, card.Header,
            note.Description));
        var weights = note.TraceNotesTo.Where(t => t.TraceNoteTypeId == structure.DerivedFromId && !t.IsDeleted())
            .GroupBy(t => t.ToId).ToDictionary(g => g.Key, g => g.First().Weight);
        foreach (var trace in note.TraceNotesTo.Where(t => t.TraceNoteTypeId == structure.DerivedFromId))
            trace.SetIsDeleted(true);
        foreach (var source in prepared.Sources.Sources ?? new List<ExtractionSourceDto>())
            weights[source.NoteId] = source.Score;
        var order = 0;
        foreach (var sourceId in sourceIds)
            note.TraceNotesTo.Add(new TraceNoteDto
            {
                ToId = sourceId, TraceNoteTypeId = structure.DerivedFromId, Order = ++order, Weight = weights.GetValueOrDefault(sourceId, 1)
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
        await KntGlossaryProposals.AddFromCardAsync(Service, saved.Entity, card.Name, Param, now);
        result.Entity = saved.Entity.GetSimpleDto<NoteDto>();
        return result;
    }
}

// KNote Atlas, stage 5 (K14, K16, K19): the maintenance of the knowledge base (KnowledgeMaintenanceJob), Staff, only with the job on and
// its lease in this installation. The next card due: never written, or with a source deleted or changed (its fingerprint, not its date),
// «People's notes» changed, or new notes of its subject (the search of the card, only when notes changed since it was written); one with
// no source left is archived here, without the AI. Never one edited by hand or archived (K7, K19), nor one of Skip (taken in this run).
[KntAuthorize(EnumRoles.Staff)]
public class KntKnowledgeNextCardToMaintainAsyncCommand : KntCommandServiceBase<KnowledgeMaintenanceTakeDto, Result<KnowledgeCardDueDto>>
{
    private readonly CancellationToken _cancellationToken;

    public KntKnowledgeNextCardToMaintainAsyncCommand(IKntService service, KnowledgeMaintenanceTakeDto take, CancellationToken cancellationToken)
        : base(service, take ?? new KnowledgeMaintenanceTakeDto())
    {
        _cancellationToken = cancellationToken;
    }

    public override async Task<Result<KnowledgeCardDueDto>> Execute()
    {
        var result = new Result<KnowledgeCardDueDto>();
        if (await KntKnowledgeCommandsCommon.CannotMaintainAsync(Service, result))
            return result;
        var cards = await KntKnowledgeNotes.GetCardsAsync(Service, result);
        if (!result.IsValid)
            return result;
        var ordered = KnowledgeMaintenanceRules.Ordered(cards, Param.Skip, Param.Last);
        if (ordered.Count == 0)
            return result;

        // The notes a card can read now: the ones that exist and are not KNote's own.
        var classifications = await Repository.Notes.GetClassificationsAsync();
        if (!classifications.IsValid)
        {
            result.AddListErrorMessage(classifications.ListErrorMessage);
            return result;
        }
        var context = await KntNoisePolicy.LoadContextAsync(Service);
        var existing = classifications.Entity
            .Where(n => !context.KNoteFolderIds.Contains(n.FolderId) && !(n.NoteTypeId is Guid t && context.KNoteNoteTypeIds.Contains(t)))
            .Select(n => n.NoteId).ToHashSet();
        var settings = await KntKnowledgeNotes.ReadSettingsAsync(Service);

        foreach (var card in ordered)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            var due = await DueAsync(card, existing, settings, result);
            if (!result.IsValid)
                return result;
            if (due.Reason == EnumKnowledgeDueReason.None)
                continue;
            if (due.Reason == EnumKnowledgeDueReason.Archived && !await ArchiveAsync(card, due, result))
                return result;
            result.Entity = due;
            return result;
        }
        return result;
    }

    private async Task<KnowledgeCardDueDto> DueAsync(KnowledgeCardInfoDto card, HashSet<Guid> existing, KnowledgeSettingsDto settings, ResultBase result)
    {
        if (!card.IsWritten)
            return KnowledgeMaintenanceRules.Due(card, existing, null, null);

        var date = card.Header.ReadSince.Value;
        var changed = await Repository.History.GetNotesChangedBetweenAsync(date, null);
        if (!changed.IsValid)
        {
            result.AddListErrorMessage(changed.ListErrorMessage);
            return null;
        }
        var changedSince = changed.Entity.Select(r => r.EntityId).Where(existing.Contains).ToHashSet();

        // The fingerprints now of the sources with a change since it was written: only those are read.
        var read = card.Header.Sources.Select(s => s.NoteId).ToHashSet();
        var sources = await KntExtractionSources.SourcesAsync(Service, read.Where(existing.Contains), result);
        if (sources == null)
            return null;
        var modified = sources.ToDictionary(s => s.Key, s => s.Value.ModificationDateTime);
        var current = new Dictionary<Guid, string>();
        foreach (var noteId in KnowledgeMaintenanceRules.Candidates(card, changedSince, modified))
            if (sources.TryGetValue(noteId, out var source))
                current[noteId] = await KntExtractionSources.HashAsync(Service, source);
        var note = await Service.Notes.GetAsync(card.NoteId);
        var peopleNotes = note.IsValid ? KnowledgeCard.PeopleNotesHash(note.Entity.Description) : null;

        var due = KnowledgeMaintenanceRules.Due(card, existing, current, peopleNotes);
        if (due.Reason != EnumKnowledgeDueReason.None || !changedSince.Any(id => !read.Contains(id)))
            return due;

        // K16 3: notes new or changed since it was written; the search of the card says whether they are of its subject.
        var found = await KntKnowledgeCommandsCommon.SearchAsync(Service, card, settings, _cancellationToken, result, searchOnly: true);
        if (found == null || !result.IsValid)
            return null;
        var news = KnowledgeMaintenanceRules.NewNotes(card, found.Sources, changedSince);
        if (news.Count > 0)
        {
            due.Reason = EnumKnowledgeDueReason.NewNotes;
            due.Notes = news;
        }
        return due;
    }

    // K19: with no source left, archived by KNote (noted in the history as KNote's), and the catalog written again.
    private async Task<bool> ArchiveAsync(KnowledgeCardInfoDto card, KnowledgeCardDueDto due, ResultBase result)
    {
        var structure = await KntKnowledgeNotes.EnsureAsync(Service, result);
        if (!result.IsValid)
            return false;
        var resNote = await Service.Notes.GetAsync(card.NoteId);
        if (!resNote.IsValid)
        {
            result.AddListErrorMessage(resNote.ListErrorMessage);
            return false;
        }
        var note = resNote.Entity;
        foreach (var attribute in (note.KAttributesDto ?? new List<NoteKAttributeDto>()).Where(a => a.KAttributeId == structure.StateId))
            attribute.Value = KntConst.KnowledgeArchived;
        Result<NoteDto> saved;
        using (KntHistoryOrigin.Begin(EnumHistoryOrigin.KNote))
            saved = await Service.Notes.SaveAsync(note);
        if (!saved.IsValid)
        {
            result.AddListErrorMessage(saved.ListErrorMessage);
            return false;
        }
        due.Card.State = KntConst.KnowledgeArchived;
        await KntKnowledgeNotes.WriteCatalogAsync(Service, structure, DateTime.Now);
        return true;
    }
}

// The same as PrepareCardAsync for the maintenance (K14): Staff, only with the job on and its lease here, and never «Rewrite» (a card a
// person edited is not written by the maintenance, K7).
[KntAuthorize(EnumRoles.Staff)]
public class KntKnowledgePrepareCardToMaintainAsyncCommand : KntKnowledgePrepareCardAsyncCommand
{
    public KntKnowledgePrepareCardToMaintainAsyncCommand(IKntService service, KnowledgeCardRequestDto request, CancellationToken cancellationToken)
        : base(service, request, cancellationToken)
    {

    }

    public override Result ValidateParam()
    {
        var result = base.ValidateParam();
        if (Param?.Rewrite == true)
            result.AddErrorMessage(KntKnowledgeTexts.MaintenanceNeverRewrites);
        return result;
    }

    public override async Task<Result<KnowledgeCardPreparedDto>> Execute()
    {
        var result = new Result<KnowledgeCardPreparedDto>();
        if (await KntKnowledgeCommandsCommon.CannotMaintainAsync(Service, result))
            return result;
        return await base.Execute();
    }
}

// The same as SaveCardAsync for the maintenance (K14): Staff, only with the job on and its lease here, and never «Rewrite».
[KntAuthorize(EnumRoles.Staff)]
public class KntKnowledgeSaveCardFromMaintenanceAsyncCommand : KntKnowledgeSaveCardAsyncCommand
{
    public KntKnowledgeSaveCardFromMaintenanceAsyncCommand(IKntService service, KnowledgeCardSaveDto card) : base(service, card)
    {

    }

    public override Result ValidateParam()
    {
        var result = base.ValidateParam();
        if (Param?.Request?.Rewrite == true)
            result.AddErrorMessage(KntKnowledgeTexts.MaintenanceNeverRewrites);
        return result;
    }

    public override async Task<Result<NoteDto>> Execute()
    {
        var result = new Result<NoteDto>();
        if (await KntKnowledgeCommandsCommon.CannotMaintainAsync(Service, result))
            return result;
        return await base.Execute();
    }
}

// K18: a contradiction of a card marked as reviewed by who is responsible: its fingerprint goes to the header and «(reviewed)» after its text
// (5.4b), with the comment, if any, in «People's notes» (KnowledgeCard.MarkReviewed). It leaves «To review» while its notes don't change
// (brought up to date by parts, it stays as it is); the card is not edited by hand: KNote writes the mark and its fingerprint follows.
[KntAuthorize(EnumRoles.ProjectManager)]
public class KntKnowledgeMarkContradictionReviewedAsyncCommand : KntCommandServiceBase<KnowledgeContradictionDto, Result<KnowledgeCardInfoDto>>
{
    public KntKnowledgeMarkContradictionReviewedAsyncCommand(IKntService service, KnowledgeContradictionDto contradiction) : base(service, contradiction)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null || Param.NoteId == Guid.Empty || string.IsNullOrWhiteSpace(Param.Hash))
            result.AddErrorMessage("The contradiction to mark is required.");
        else if ((Param.Comment?.Trim().Length ?? 0) > KnowledgeCard.MaxReviewCommentLength)
            result.AddErrorMessage($"The comment is too long: at most {KnowledgeCard.MaxReviewCommentLength} characters.");
        return result;
    }

    public override async Task<Result<KnowledgeCardInfoDto>> Execute()
    {
        var result = new Result<KnowledgeCardInfoDto>();
        var note = await KntKnowledgeCommandsCommon.GetCardAsync(Service, Param.NoteId, result);
        if (note == null)
            return result;
        var header = KnowledgeCard.ReadHeader(note.Description);
        if (header == null)
        {
            result.AddErrorMessage(KntKnowledgeTexts.WithoutHeader(note.Topic));
            return result;
        }
        if (!KnowledgeCard.ContradictionMarks(note.Description).Contains(Param.Hash))
        {
            result.AddErrorMessage(KntKnowledgeTexts.NoSuchContradiction);
            return result;
        }
        var user = string.IsNullOrWhiteSpace(Param.Comment) ? null : await Service.GetCurrentUserAsync();
        var who = string.IsNullOrWhiteSpace(user?.FullName) ? user?.UserName ?? Service.UserIdentityName : user.FullName;
        note.Description = TextLineEndings.ToCrLf(KnowledgeCard.MarkReviewed(note.Description, Param.Hash, Param.Comment, who, DateTime.Now));
        var saved = await Service.Notes.SaveAsync(note);
        if (!saved.IsValid)
        {
            result.AddListErrorMessage(saved.ListErrorMessage);
            return result;
        }
        result.Entity = KnowledgeCard.Info(saved.Entity);
        return result;
    }
}

// K19: a card archived by who is responsible (the proposal of «To review», or whenever): it is not brought up to date, it is searched and
// cited the same and the catalog puts it apart.
[KntAuthorize(EnumRoles.ProjectManager)]
public class KntKnowledgeArchiveCardAsyncCommand : KntCommandServiceBase<Guid, Result<KnowledgeCardInfoDto>>
{
    public KntKnowledgeArchiveCardAsyncCommand(IKntService service, Guid noteId) : base(service, noteId)
    {

    }

    public override async Task<Result<KnowledgeCardInfoDto>> Execute() =>
        await KntKnowledgeCommandsCommon.SetStateAsync(Service, Param, KntConst.KnowledgeArchived, new Result<KnowledgeCardInfoDto>());
}

// K19: an archived card active again; the maintenance brings it up to date (or archives it again if it has no source left).
[KntAuthorize(EnumRoles.ProjectManager)]
public class KntKnowledgeReactivateCardAsyncCommand : KntCommandServiceBase<Guid, Result<KnowledgeCardInfoDto>>
{
    public KntKnowledgeReactivateCardAsyncCommand(IKntService service, Guid noteId) : base(service, noteId)
    {

    }

    public override async Task<Result<KnowledgeCardInfoDto>> Execute() =>
        await KntKnowledgeCommandsCommon.SetStateAsync(Service, Param, KntConst.KnowledgeActive, new Result<KnowledgeCardInfoDto>());
}

// K19: «Keep» for the proposal to archive a still card (a still subject is still valid): its date goes to the header and it is not
// proposed again for KnowledgeUpdateRules.ArchiveAfterMonths.
[KntAuthorize(EnumRoles.ProjectManager)]
public class KntKnowledgeKeepCardAsyncCommand : KntCommandServiceBase<Guid, Result<KnowledgeCardInfoDto>>
{
    public KntKnowledgeKeepCardAsyncCommand(IKntService service, Guid noteId) : base(service, noteId)
    {

    }

    public override async Task<Result<KnowledgeCardInfoDto>> Execute()
    {
        var result = new Result<KnowledgeCardInfoDto>();
        var note = await KntKnowledgeCommandsCommon.GetCardAsync(Service, Param, result);
        if (note == null)
            return result;
        var header = KnowledgeCard.ReadHeader(note.Description);
        if (header == null)
        {
            result.AddErrorMessage(KntKnowledgeTexts.WithoutHeader(note.Topic));
            return result;
        }
        header.KeptDate = DateTime.Now;
        return await KntKnowledgeCommandsCommon.SaveHeaderAsync(Service, note, header, result);
    }
}

// K7, 5.4b: «Keep as edited» for a card edited by hand: the fingerprint of the part KNote writes, as the person left it, goes to the header;
// while it is the same, the card is not in «To review». Edited again, it is. The maintenance doesn't write it either way: only «Rewrite».
[KntAuthorize(EnumRoles.ProjectManager)]
public class KntKnowledgeKeepEditedCardAsyncCommand : KntCommandServiceBase<Guid, Result<KnowledgeCardInfoDto>>
{
    public KntKnowledgeKeepEditedCardAsyncCommand(IKntService service, Guid noteId) : base(service, noteId)
    {

    }

    public override async Task<Result<KnowledgeCardInfoDto>> Execute()
    {
        var result = new Result<KnowledgeCardInfoDto>();
        var note = await KntKnowledgeCommandsCommon.GetCardAsync(Service, Param, result);
        if (note == null)
            return result;
        var header = KnowledgeCard.ReadHeader(note.Description);
        if (header == null)
        {
            result.AddErrorMessage(KntKnowledgeTexts.WithoutHeader(note.Topic));
            return result;
        }
        if (header.Date == null || KnowledgeCard.IsAsWritten(note.Description))
        {
            result.AddErrorMessage(KntKnowledgeTexts.NotEdited(note.Topic));
            return result;
        }
        header.KeptEditHash = KnowledgeCard.EditHash(note.Description);
        return await KntKnowledgeCommandsCommon.SaveHeaderAsync(Service, note, header, result);
    }
}

// «To review» (K7, K18, K19): what asks for the attention of who is responsible, by card: the cards edited by hand that the maintenance no
// longer writes, the contradictions not reviewed and the proposals to archive (active cards whose sources, writing and «Keep» are older
// than KnowledgeUpdateRules.ArchiveAfterMonths). Archived cards, nothing.
[KntAuthorize(EnumRoles.Guest)]
public class KntKnowledgeGetCardsToReviewAsyncCommand : KntCommandServiceBase<Result<List<KnowledgeReviewItemDto>>>
{
    public KntKnowledgeGetCardsToReviewAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<List<KnowledgeReviewItemDto>>> Execute()
    {
        var result = new Result<List<KnowledgeReviewItemDto>> { Entity = new List<KnowledgeReviewItemDto>() };
        var cards = await KntKnowledgeNotes.GetCardsAsync(Service, result);
        if (!result.IsValid)
            return result;
        var mark = await KntCitationMark.ReadAsync(Service);
        var now = DateTime.Now;
        foreach (var card in cards.Where(c => !c.IsArchived)
            .OrderBy(c => GlossaryTable.Normalize(c.Name), StringComparer.Ordinal).ThenBy(c => c.NoteNumber))
        {
            KnowledgeReviewItemDto Item(EnumKnowledgeReviewKind kind) =>
                new() { NoteId = card.NoteId, NoteNumber = card.NoteNumber, Name = card.Name, Kind = kind };

            if (card.EditedByHand && !card.EditKept)
                result.Entity.Add(Item(EnumKnowledgeReviewKind.EditedByHand));

            var note = await Service.Notes.GetAsync(card.NoteId);
            if (!note.IsValid)
            {
                result.AddListErrorMessage(note.ListErrorMessage);
                return result;
            }
            var reviewed = (card.Header?.ReviewedContradictions ?? new List<string>()).ToHashSet();
            foreach (var (hash, text) in KnowledgeCard.ContradictionLines(note.Entity.Description).Where(c => !reviewed.Contains(c.Hash)))
            {
                var item = Item(EnumKnowledgeReviewKind.Contradiction);
                item.Text = text;
                item.Hash = hash;
                item.Notes = NoteCitationLinker.Citations(text, mark).Distinct().ToList();
                result.Entity.Add(item);
            }

            if (!card.IsWritten)
                continue;
            var sources = await KntExtractionSources.SourcesAsync(Service, card.Header.Sources.Select(s => s.NoteId), result);
            if (sources == null)
                return result;
            DateTime? lastChange = sources.Count == 0 ? null : sources.Values.Max(s => s.ModificationDateTime);
            if (KnowledgeUpdateRules.ProposeArchive(lastChange, card.Header.Date, card.Header.KeptDate, now) is DateTime since)
            {
                var item = Item(EnumKnowledgeReviewKind.ArchiveProposal);
                item.Since = since;
                result.Entity.Add(item);
            }
        }
        return result;
    }
}

// The candidates (K9): the ones of the last detection and the ones people proposed (none before the first one).
[KntAuthorize(EnumRoles.Guest)]
public class KntKnowledgeGetCandidatesAsyncCommand : KntCommandServiceBase<Result<KnowledgeCandidatesDto>>
{
    public KntKnowledgeGetCandidatesAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<KnowledgeCandidatesDto>> Execute() =>
        new Result<KnowledgeCandidatesDto>(await KntKnowledgeCandidates.ReadAsync(Service));
}

// A candidate accepted (K12): its card created, as «New card…» does, with the name and the classes of the person and its first notes to
// start from; creating it takes the candidate out of the list.
[KntAuthorize(EnumRoles.ProjectManager)]
public class KntKnowledgeAcceptCandidateAsyncCommand : KntCommandServiceBase<KnowledgeCandidateAcceptDto, Result<NoteDto>>
{
    public KntKnowledgeAcceptCandidateAsyncCommand(IKntService service, KnowledgeCandidateAcceptDto candidate) : base(service, candidate)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (string.IsNullOrWhiteSpace(Param?.Key))
            result.AddErrorMessage(KntKnowledgeCandidateTexts.Required);
        else if (KnowledgeRules.NameError(Param.Name, null) is string error)
            result.AddErrorMessage(error);
        return result;
    }

    public override async Task<Result<NoteDto>> Execute()
    {
        var result = new Result<NoteDto>();
        var candidate = (await KntKnowledgeCandidates.ReadAsync(Service)).Candidates.FirstOrDefault(c => c.Key == Param.Key);
        if (candidate == null)
        {
            result.AddErrorMessage(KntKnowledgeCandidateTexts.NotThere);
            return result;
        }
        var created = await Service.Knowledge.CreateCardAsync(new KnowledgeCardNewDto
        {
            Name = Param.Name, Classes = Param.Classes ?? new(),
            StartNoteIds = (candidate.NoteIds ?? new()).Take(KnowledgeCandidateRules.MaxStartNotes).ToList()
        });
        if (!created.IsValid)
            return created;
        await KntKnowledgeCommandsCommon.DecideAsync(Service, candidate, dismiss: KnowledgeCandidateRules.Key(Param.Name) != candidate.Key);
        return created;
    }
}

// «Add to a card…» (5.5c): the notes of a candidate or of a saved extraction added to a card that exists, in its header: the next writing
// reads them (KntKnowledgeUpdate) and, from then on, they are read as the ones it started from. Only the new ones for the card
// (KnowledgeAddRules.For), that exist and are not KNote's own. The text of the card is not changed (it is not edited by hand). The candidate
// is decided, also if the card had all its notes; the extraction is not changed. With ProposeVariant (5.6), the name of the candidate is
// proposed for the glossary as another way of writing the name of the card.
[KntAuthorize(EnumRoles.ProjectManager)]
public class KntKnowledgeAddNotesToCardAsyncCommand : KntCommandServiceBase<KnowledgeAddNotesDto, Result<KnowledgeAddedNotesDto>>
{
    public KntKnowledgeAddNotesToCardAsyncCommand(IKntService service, KnowledgeAddNotesDto notes) : base(service, notes)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null || Param.CardNoteId == Guid.Empty)
            result.AddErrorMessage(KntKnowledgeTexts.NotACard);
        else if (string.IsNullOrWhiteSpace(Param.CandidateKey) == (Param.ExtractionNoteId == null))
            result.AddErrorMessage(KntKnowledgeTexts.AddFromWhere);
        return result;
    }

    public override async Task<Result<KnowledgeAddedNotesDto>> Execute()
    {
        var result = new Result<KnowledgeAddedNotesDto>();
        KnowledgeCandidateDto candidate = null;
        List<Guid> noteIds;
        if (Param.ExtractionNoteId is Guid extractionId)
        {
            var (_, extraction) = await KntKnowledgeCommandsCommon.GetExtractionAsync(Service, extractionId);
            if (extraction == null)
            {
                result.AddErrorMessage(KntKnowledgeCandidateTexts.NotAnExtraction);
                return result;
            }
            noteIds = (extraction.Sources ?? new()).Select(s => s.NoteId).ToList();
        }
        else
        {
            candidate = (await KntKnowledgeCandidates.ReadAsync(Service)).Candidates.FirstOrDefault(c => c.Key == Param.CandidateKey);
            if (candidate == null)
            {
                result.AddErrorMessage(KntKnowledgeCandidateTexts.NotThere);
                return result;
            }
            noteIds = candidate.NoteIds ?? new();
        }

        var note = await KntKnowledgeCommandsCommon.GetCardAsync(Service, Param.CardNoteId, result);
        if (note == null)
            return result;
        var card = KnowledgeCard.Info(note);
        if (card.Header == null || card.IsArchived)
        {
            result.AddErrorMessage(card.Header == null ? KntKnowledgeTexts.WithoutHeader(card.Name) : KntKnowledgeTexts.Archived(card.Name));
            return result;
        }
        var usable = await KntKnowledgeCommandsCommon.UsableNotesAsync(Service, result);
        if (usable == null)
            return result;
        var plan = KnowledgeAddRules.For(card, noteIds.Where(usable.Contains));
        if (plan.ToAdd.Count == 0 && (candidate == null || plan.LeftOut > 0))
        {
            result.AddErrorMessage(plan.LeftOut > 0 ? KntKnowledgeTexts.CardFull(card.Name) : KntKnowledgeTexts.NothingToAdd(card.Name));
            return result;
        }
        if (plan.ToAdd.Count > 0)
        {
            KnowledgeAddRules.AddTo(card.Header, plan.ToAdd);
            var saved = await KntKnowledgeCommandsCommon.SaveHeaderAsync(Service, note, card.Header, new Result<KnowledgeCardInfoDto>());
            if (!saved.IsValid)
            {
                result.AddListErrorMessage(saved.ListErrorMessage);
                return result;
            }
            card = saved.Entity;
        }
        if (candidate != null)
            await KntKnowledgeCommandsCommon.DecideAsync(Service, candidate, dismiss: true);
        result.Entity = new KnowledgeAddedNotesDto
        {
            Card = card, Added = plan.ToAdd.Count, AlreadyThere = plan.AlreadyThere, LeftOut = plan.LeftOut,
            VariantProposed = Param.ProposeVariant && candidate != null
                && await KntGlossaryProposals.AddVariantAsync(Service, candidate.Name, card, DateTime.Now)
        };
        return result;
    }
}

// A candidate dismissed (K12): kept as dismissed first, so that a detection at the same time doesn't bring it back, and out of the list.
[KntAuthorize(EnumRoles.ProjectManager)]
public class KntKnowledgeDismissCandidateAsyncCommand : KntCommandServiceBase<string, Result<KnowledgeCandidatesDto>>
{
    public KntKnowledgeDismissCandidateAsyncCommand(IKntService service, string key) : base(service, key)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (string.IsNullOrWhiteSpace(Param))
            result.AddErrorMessage(KntKnowledgeCandidateTexts.Required);
        return result;
    }

    public override async Task<Result<KnowledgeCandidatesDto>> Execute()
    {
        var result = new Result<KnowledgeCandidatesDto>();
        var candidate = (await KntKnowledgeCandidates.ReadAsync(Service)).Candidates.FirstOrDefault(c => c.Key == Param);
        if (candidate == null)
            result.AddErrorMessage(KntKnowledgeCandidateTexts.NotThere);
        else if (!await KntKnowledgeCandidates.AddDismissedAsync(Service, candidate, DateTime.Now)
            || !await KntKnowledgeCandidates.RemoveAsync(Service, candidate.Key))
            result.AddErrorMessage(KntKnowledgeCandidateTexts.Busy);
        else
            result.Entity = await KntKnowledgeCandidates.ReadAsync(Service);
        return result;
    }
}

// «Propose as knowledge card» (K13): a candidate from a saved extraction, with the notes it read, or from the notes of a conversation with
// the assistant (L9, the first MaxStartNotes); a ProjectManager decides it. A person can propose what was dismissed before.
[KntAuthorize(EnumRoles.Staff)]
public class KntKnowledgeProposeCardAsyncCommand : KntCommandServiceBase<KnowledgeCardProposalDto, Result<KnowledgeCandidateDto>>
{
    public KntKnowledgeProposeCardAsyncCommand(IKntService service, KnowledgeCardProposalDto proposal) : base(service, proposal)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null || (Param.ExtractionNoteId == Guid.Empty) == (Param.NoteIds == null))
            result.AddErrorMessage(KntKnowledgeCandidateTexts.NotAnExtraction);
        else if (KnowledgeRules.NameError(Param.Name, null) is string error)
            result.AddErrorMessage(error);
        return result;
    }

    public override async Task<Result<KnowledgeCandidateDto>> Execute()
    {
        var result = new Result<KnowledgeCandidateDto>();
        NoteDto extraction = null;
        IEnumerable<Guid> sources = Param.NoteIds;
        if (sources == null)
        {
            (extraction, var header) = await KntKnowledgeCommandsCommon.GetExtractionAsync(Service, Param.ExtractionNoteId);
            if (header == null)
            {
                result.AddErrorMessage(KntKnowledgeCandidateTexts.NotAnExtraction);
                return result;
            }
            sources = (header.Sources ?? new()).Select(s => s.NoteId);
        }
        var cards = await KntKnowledgeNotes.GetCardsAsync(Service, result);
        if (!result.IsValid)
            return result;
        if (KnowledgeRules.NameError(Param.Name, cards) is string error)
        {
            result.AddErrorMessage(error);
            return result;
        }
        var key = KnowledgeCandidateRules.Key(Param.Name);
        if ((await KntKnowledgeCandidates.ReadAsync(Service)).Candidates.Any(c => c.Key == key && KnowledgeCandidateRules.IsProposed(c)))
        {
            result.AddErrorMessage(KntKnowledgeCandidateTexts.Proposed(KnowledgeRules.Name(Param.Name)));
            return result;
        }

        var classifications = await Repository.Notes.GetClassificationsAsync();
        var usable = await KntKnowledgeCommandsCommon.UsableNotesAsync(Service, result);
        if (usable == null)
            return result;
        var notes = (classifications.Entity ?? new()).ToDictionary(n => n.NoteId);
        var ids = sources.Where(usable.Contains).Distinct().ToList();
        if (extraction == null)
        {
            ids = ids.Take(KnowledgeCandidateRules.MaxStartNotes).ToList();
            if (ids.Count == 0)
            {
                result.AddErrorMessage(KntKnowledgeCandidateTexts.NoUsableNotes);
                return result;
            }
        }
        var texts = await Repository.Notes.GetNoteTextsAsync(ids.Take(KnowledgeCandidateRules.MaxSamples).ToList());
        var candidate = new KnowledgeCandidateDto
        {
            Key = key, Name = KnowledgeRules.Name(Param.Name),
            Source = extraction != null ? EnumKnowledgeCandidateSource.Extraction : EnumKnowledgeCandidateSource.Assistant,
            Notes = ids.Count, Folders = ids.Select(id => notes.GetValueOrDefault(id)?.FolderId).Distinct().Count(),
            NoteIds = ids.Take(KnowledgeCandidateRules.MaxNoteIds).ToList(),
            Samples = (texts.Entity ?? new()).OrderBy(t => ids.IndexOf(t.NoteId))
                .Select(t => new AtlasNoteRefDto { NoteId = t.NoteId, NoteNumber = notes.GetValueOrDefault(t.NoteId)?.NoteNumber ?? 0, Topic = t.Topic }).ToList(),
            ExtractionNoteId = extraction?.NoteId, ExtractionNoteNumber = extraction?.NoteNumber,
            ProposedBy = Service.UserIdentityName, ProposedDate = DateTime.Now
        };
        if (await KntKnowledgeCandidates.AddProposalAsync(Service, candidate))
            result.Entity = candidate;
        else
            result.AddErrorMessage(KntKnowledgeCandidateTexts.Busy);
        return result;
    }
}

// The detection of the candidates (K10, K11), for the maintenance: Staff, only with the job on and its lease here, once a day at most.
// Without the AI. Canceled, nothing is written: the next run starts it again.
[KntAuthorize(EnumRoles.Staff)]
public class KntKnowledgeDetectCandidatesAsyncCommand : KntCommandServiceBase<Result<KnowledgeDetectionDto>>
{
    private readonly CancellationToken _cancellationToken;

    public KntKnowledgeDetectCandidatesAsyncCommand(IKntService service, CancellationToken cancellationToken) : base(service)
    {
        _cancellationToken = cancellationToken;
    }

    public override async Task<Result<KnowledgeDetectionDto>> Execute()
    {
        var result = new Result<KnowledgeDetectionDto>();
        if (await KntKnowledgeCommandsCommon.CannotMaintainAsync(Service, result))
            return result;
        var last = await KntKnowledgeCandidates.ReadAsync(Service);
        if (last.DetectedDate?.Date == DateTime.Today)
        {
            result.Entity = new KnowledgeDetectionDto { Ran = false, Candidates = last.Candidates.Count };
            return result;
        }
        try
        {
            var detection = await KntKnowledgeCandidates.DetectAsync(Service, result, _cancellationToken);
            if (detection != null)
                result.Entity = await KntKnowledgeCandidates.KeepAsync(Service, detection, DateTime.Now, result);
        }
        catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
        {
            result.Entity = new KnowledgeDetectionDto { Canceled = true, Candidates = last.Candidates.Count };
        }
        return result;
    }
}

internal static class KntKnowledgeCommandsCommon
{
    // The state of a card (K19, Active or Archived), noted in the history with the origin of who changes it, and the catalog written again.
    public static async Task<Result<KnowledgeCardInfoDto>> SetStateAsync(IKntService service, Guid noteId, string state, Result<KnowledgeCardInfoDto> result)
    {
        var structure = await KntKnowledgeNotes.EnsureAsync(service, result);
        if (!result.IsValid)
            return result;
        var note = await GetCardAsync(service, noteId, result);
        if (note == null)
            return result;
        foreach (var attribute in (note.KAttributesDto ?? new List<NoteKAttributeDto>()).Where(a => a.KAttributeId == structure.StateId))
            attribute.Value = state;
        var saved = await service.Notes.SaveAsync(note);
        if (!saved.IsValid)
        {
            result.AddListErrorMessage(saved.ListErrorMessage);
            return result;
        }
        await KntKnowledgeNotes.WriteCatalogAsync(service, structure, DateTime.Now);
        result.Entity = KnowledgeCard.Info(saved.Entity);
        return result;
    }

    // A card with this header and the rest of its text as it is (K18, K19).
    public static async Task<Result<KnowledgeCardInfoDto>> SaveHeaderAsync(IKntService service, NoteDto note, KnowledgeCardHeaderDto header,
        Result<KnowledgeCardInfoDto> result)
    {
        note.Description = TextLineEndings.ToCrLf(KnowledgeCard.WithHeader(note.Description, header));
        var saved = await service.Notes.SaveAsync(note);
        if (!saved.IsValid)
        {
            result.AddListErrorMessage(saved.ListErrorMessage);
            return result;
        }
        result.Entity = KnowledgeCard.Info(saved.Entity);
        return result;
    }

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

    // The note of a saved extraction and its header; without header (null), it is not one or it lost it.
    public static async Task<(NoteDto Note, ExtractionHeaderDto Header)> GetExtractionAsync(IKntService service, Guid noteId)
    {
        var types = await service.NoteTypes.GetAllAsync();
        var extractionTypes = (types.Entity ?? new()).Where(t => t.Name == KntConst.ExtractionTag).Select(t => t.NoteTypeId).ToHashSet();
        var resNote = await service.Notes.GetAsync(noteId);
        var note = resNote.IsValid ? resNote.Entity : null;
        return (note, note?.NoteTypeId is Guid typeId && extractionTypes.Contains(typeId) ? ExtractionDocument.ReadHeader(note.Description) : null);
    }

    // A candidate decided without a card of its name: kept as dismissed, or the next detection would find it again, and out of the list.
    public static async Task DecideAsync(IKntService service, KnowledgeCandidateDto candidate, bool dismiss)
    {
        var decided = !dismiss || await KntKnowledgeCandidates.AddDismissedAsync(service, candidate, DateTime.Now);
        if (!await KntKnowledgeCandidates.RemoveAsync(service, candidate.Key) || !decided)
            service.Logger?.LogWarning("KNote Atlas: the candidate «{candidate}» was accepted but could not be taken out of the list.", candidate.Name);
    }

    // The search of a card (K4, K26): an extraction with one concept, its name, with the variants of the glossary as keywords, and the notes
    // it starts from and the ones added later (5.5c); at most the sources of the settings, the ones added not counted. searchOnly: the
    // notes found, not read (the maintenance, K16).
    public static async Task<ExtractionPreparedDto> SearchAsync(IKntService service, KnowledgeCardInfoDto card, KnowledgeSettingsDto settings,
        CancellationToken cancellationToken, ResultBase result, bool searchOnly = false)
    {
        var concepts = await ConceptsAsync(service, card);
        var request = new ExtractionRequestDto { Request = KnowledgeRules.Name(card.Name), Concepts = concepts };
        return await KntExtractionSources.PrepareAsync(service, request, cancellationToken, result,
            KnowledgeAddRules.MaxSources(settings.MaxSources, card.Header), KnowledgeAddRules.Chosen(card.Header), Terms(concepts), searchOnly);
    }

    // The concept of a card: its name, with the variants of the glossary as keywords.
    public static async Task<List<ExtractionConceptDto>> ConceptsAsync(IKntService service, KnowledgeCardInfoDto card)
    {
        var terms = await service.AtlasContext.FindGlossaryTermsAsync(new List<string> { card.Name });
        var name = KnowledgeRules.Name(card.Name);
        return ExtractionPlanRules.WithGlossary(
            new List<ExtractionConceptDto> { new() { Name = name, Phrases = { name }, Keywords = { name } } },
            terms.IsValid ? terms.Entity ?? new List<GlossaryTermDto>() : new List<GlossaryTermDto>());
    }

    // The words that name the subject of a card, for the passages of its long notes (KnowledgeReadingRules).
    public static List<string> Terms(IEnumerable<ExtractionConceptDto> concepts) =>
        concepts.SelectMany(c => c.Keywords.Concat(c.Phrases)).Distinct().ToList();

    // The notes a card can read now: the ones that exist and are not KNote's own. Null: an error.
    public static async Task<HashSet<Guid>> UsableNotesAsync(IKntService service, ResultBase result)
    {
        var classifications = await service.Repository.Notes.GetClassificationsAsync();
        if (!classifications.IsValid)
        {
            result.AddListErrorMessage(classifications.ListErrorMessage);
            return null;
        }
        var context = await KntNoisePolicy.LoadContextAsync(service);
        return classifications.Entity
            .Where(n => !context.KNoteFolderIds.Contains(n.FolderId) && !(n.NoteTypeId is Guid t && context.KNoteNoteTypeIds.Contains(t)))
            .Select(n => n.NoteId).ToHashSet();
    }

    // Why the maintenance can't work with the cards here now (K14: the job off, or its lease elsewhere), or null.
    public static async Task<bool> CannotMaintainAsync(IKntService service, ResultBase result)
    {
        if (await Jobs.KnowledgeMaintenance.CannotMaintainAsync(service) is not string reason)
            return false;
        result.AddErrorMessage(reason);
        return true;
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

    public const string MaintenanceNeverRewrites = "The maintenance of the knowledge base never rewrites a card: only a person asks for «Rewrite».";

    public static string UpToDate(string name, DateTime since) =>
        $"Nothing changed since {since:yyyy-MM-dd HH:mm}: «{name}» is up to date. «Rewrite» writes it again from all its notes.";

    public static string NoStartNote(int number) => $"There is no note #{number} to start from (or it is a note of KNote).";

    public const string NoSuchContradiction = "The card no longer has that contradiction: it was written again meanwhile.";

    public static string WrittenMeanwhile(string name) => $"«{name}» was written again meanwhile: bring it up to date again.";

    public static string WithoutHeader(string name) =>
        $"«{name}» lost the hidden data KNote keeps at its beginning (a person edited it): «Rewrite» writes it again with them.";

    public const string AddFromWhere = "Choose a candidate or a saved extraction to add its notes.";

    public static string NothingToAdd(string name) => $"«{name}» has all those notes already.";

    public static string CardFull(string name) =>
        $"«{name}» has {KnowledgeAddRules.MaxCardNotes} notes chosen by people already, the most a card reads: no more can be added.";

    public static string NotEdited(string name) => $"«{name}» is as KNote wrote it: there is no edition to keep.";
}
