using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using Microsoft.Extensions.Logging;

namespace KNote.Service.Core;

/// <summary>
/// The notes of the knowledge base (KNote Atlas, stage 5, K1-K3, K36): the type of the cards with its attributes Classes (TagsValue) and
/// State (Active, Archived), their folder and the relation @DerivedFrom, created the first time; the list of Classes kept from the classes
/// of the profile (only added: a class removed from the profile stays); the cards as they are read; the catalog, a note of the system
/// written again without the AI each time a card changes; and the settings (AI/AI_KNOWLEDGE_SETTINGS). Nothing here is created by
/// reading: only by the commands that create or write a card.
/// </summary>
internal static class KntKnowledgeNotes
{
    public const string BypassReason = "KNote Atlas: the type, the attributes, the folder and the catalog of the knowledge base (stage 5)";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly string[] States = { KntConst.KnowledgeActive, KntConst.KnowledgeArchived };

    /// <summary>What a card needs: its type, its attributes, its folder and the relation with its sources.</summary>
    public sealed record Structure(Guid CardTypeId, Guid ClassesId, Guid StateId, FolderInfoDto Folder, Guid DerivedFromId);

    /// <summary>The type, the attributes, the folder and the relation of the cards, created if missing; the classes of the profile added.</summary>
    public static async Task<Structure> EnsureAsync(IKntService service, ResultBase result, IEnumerable<string> moreClasses = null)
    {
        var typeId = await KntSystemNotes.EnsureNoteTypeAsync(service, KntConst.KnowledgeCardTag,
            "KNote Atlas: the cards of the knowledge base, what the notes say about a subject", BypassReason, result);
        if (!result.IsValid)
            return null;
        var classesId = await KntSystemNotes.EnsureAttributeAsync(service, typeId, KntConst.KnowledgeClassesAttribute,
            "The classes of the card: the ones of the profile («Knowledge base classes»)", 1, BypassReason, result, EnumKAttributeDataType.TagsValue);
        var stateId = await KntSystemNotes.EnsureAttributeAsync(service, typeId, KntConst.KnowledgeStateAttribute,
            "Active: KNote keeps it up to date; Archived: it is not brought up to date", 2, BypassReason, result, tabulatedValues: States);
        var folder = await KntSystemNotes.EnsureFolderAsync(service, KntConst.KnowledgeFolderName, BypassReason, result);
        var derivedFromId = await KntSystemNotes.EnsureTraceNoteTypeAsync(service, KntConst.DerivedFromTraceNoteType,
            "Where a summary of KNote Atlas comes from", BypassReason, result);
        if (!result.IsValid)
            return null;
        await AddClassesAsync(service, classesId, (await ProfileClassesAsync(service)).Concat(moreClasses ?? Enumerable.Empty<string>()));
        return new Structure(typeId, classesId, stateId, folder, derivedFromId);
    }

    /// <summary>The classes the profile says (its oldest note, section «Knowledge base classes»); none without a profile.</summary>
    public static async Task<List<string>> ProfileClassesAsync(IKntService service)
    {
        var result = new Result();
        var profile = await KntAtlasNotes.FindFirstAsync(service, KntConst.ProfileTag, result);
        return profile == null ? new List<string>() : KnowledgeClasses.FromProfile(KntAtlasNotes.Text(service, profile));
    }

    /// <summary>
    /// After the profile is saved (K1): its classes added to the list of Classes, if the knowledge base exists already (nothing is created).
    /// A failure is only logged: the profile is saved.
    /// </summary>
    public static async Task AfterProfileSavedAsync(IKntService service, Guid? noteTypeId)
    {
        try
        {
            if (noteTypeId == null)
                return;
            var types = await service.NoteTypes.GetAllAsync();
            var all = types.Entity ?? new List<NoteTypeDto>();
            if (all.FirstOrDefault(t => t.NoteTypeId == noteTypeId)?.Name != KntConst.ProfileTag)
                return;
            var cardType = all.Where(t => t.Name == KntConst.KnowledgeCardTag).OrderBy(t => t.NoteTypeId).FirstOrDefault();
            if (cardType == null)
                return;
            var attributes = await service.KAttributes.GetAllAsync(cardType.NoteTypeId);
            var classes = (attributes.Entity ?? new()).FirstOrDefault(a => a.NoteTypeId == cardType.NoteTypeId && a.Name == KntConst.KnowledgeClassesAttribute);
            if (classes != null)
                await AddClassesAsync(service, classes.KAttributeId, await ProfileClassesAsync(service));
        }
        catch (Exception ex)
        {
            service.Logger?.LogWarning(ex, "KNote Atlas: the classes of the profile could not be added to the attribute of the cards.");
        }
    }

    /// <summary>
    /// The classes not in the list of the attribute Classes yet, added at its end (K1: KNote never removes one). Noted as a change of the
    /// structure made by KNote. A failure is only logged: the list is brought up to date the next time.
    /// </summary>
    public static async Task AddClassesAsync(IKntService service, Guid classesAttributeId, IEnumerable<string> classes)
    {
        try
        {
            var wanted = KnowledgeClasses.AsInProfile(classes, Array.Empty<string>());
            if (wanted.Count == 0)
                return;
            var attribute = await service.KAttributes.GetAsync(classesAttributeId);
            if (!attribute.IsValid || attribute.Entity == null)
                return;
            var values = attribute.Entity.KAttributeValues ?? new List<KAttributeTabulatedValueDto>();
            var missing = KnowledgeClasses.Missing(wanted, values.Select(v => v.Value));
            if (missing.Count == 0)
                return;
            var order = values.Count == 0 ? 0 : values.Max(v => v.Order);
            foreach (var name in missing)
                values.Add(new KAttributeTabulatedValueDto { Value = name, Description = name, Order = ++order });
            attribute.Entity.KAttributeValues = values;
            Result<KAttributeDto> saved;
            using (KntHistoryOrigin.Begin(EnumHistoryOrigin.KNote))
            using (KntAuthorizationBypass.Begin(service, BypassReason))
                saved = await service.KAttributes.SaveAsync(attribute.Entity);
            if (!saved.IsValid)
                service.Logger?.LogWarning("KNote Atlas: the classes {classes} could not be added to the attribute of the cards: {error}",
                    string.Join(", ", missing), saved.ErrorMessage);
        }
        catch (Exception ex)
        {
            service.Logger?.LogWarning(ex, "KNote Atlas: the classes could not be added to the attribute of the cards.");
        }
    }

    /// <summary>The cards of the repository, as they are now (none if the knowledge base doesn't exist yet: nothing is created).</summary>
    public static async Task<List<KnowledgeCardInfoDto>> GetCardsAsync(IKntService service, ResultBase result)
    {
        var cards = new List<KnowledgeCardInfoDto>();
        foreach (var minimal in await KntAtlasNotes.FindAsync(service, KntConst.KnowledgeCardTag, result))
        {
            var note = await service.Notes.GetAsync(minimal.NoteId);
            if (!note.IsValid)
            {
                result.AddListErrorMessage(note.ListErrorMessage);
                return cards;
            }
            cards.Add(Info(note.Entity));
        }
        return cards;
    }

    /// <summary>A card as it is read: its name, classes and state (attributes; no state is Active), its header and whether a person edited it.</summary>
    public static KnowledgeCardInfoDto Info(NoteDto note)
    {
        string Attribute(string name) => note.KAttributesDto?.FirstOrDefault(a => a.Name == name)?.Value;
        var state = Attribute(KntConst.KnowledgeStateAttribute);
        return new KnowledgeCardInfoDto
        {
            NoteId = note.NoteId,
            NoteNumber = note.NoteNumber,
            Name = note.Topic,
            Classes = TagsValueRules.Split(Attribute(KntConst.KnowledgeClassesAttribute)),
            State = string.IsNullOrWhiteSpace(state) ? KntConst.KnowledgeActive : state.Trim(),
            Header = KnowledgeCard.ReadHeader(note.Description),
            EditedByHand = !KnowledgeCard.IsAsWritten(note.Description),
            EditKept = KnowledgeCard.IsEditKept(note.Description)
        };
    }

    /// <summary>
    /// The catalog (K3) written again from the cards as they are now: its note (one of the system, in the folder of the cards) created the
    /// first time. Written by KNote, out of the history. A failure is only logged: the card is saved.
    /// </summary>
    public static async Task WriteCatalogAsync(IKntService service, Structure structure, DateTime now)
    {
        try
        {
            var result = new Result();
            var cards = await GetCardsAsync(service, result);
            if (!result.IsValid)
                throw new InvalidOperationException(result.ErrorMessage);
            var text = TextLineEndings.ToCrLf(KnowledgeCatalog.Build(cards, await ProfileClassesAsync(service), now, await KntCitationMark.ReadAsync(service)));

            var typeId = await KntSystemNotes.EnsureNoteTypeAsync(service, KntConst.KnowledgeCatalogTag,
                "KNote Atlas: the catalog of the knowledge base, written by KNote", BypassReason, result);
            if (!result.IsValid)
                throw new InvalidOperationException(result.ErrorMessage);
            var noteId = await KntSystemNotes.FindOrCreateAsync(service, result,
                find: async () => (await KntAtlasNotes.FindAsync(service, KntConst.KnowledgeCatalogTag, result)).FirstOrDefault()?.NoteId ?? Guid.Empty,
                create: async () =>
                {
                    var created = await service.Notes.NewAsync(new NoteInfoDto { NoteTypeId = typeId });
                    if (!created.IsValid)
                    {
                        result.AddListErrorMessage(created.ListErrorMessage);
                        return Guid.Empty;
                    }
                    var note = created.Entity;
                    note.Topic = KntConst.KnowledgeCatalogTopic;
                    note.Description = text;
                    note.NoteTypeId = typeId;
                    note.FolderId = structure.Folder.FolderId;
                    note.Tags ??= "";
                    var saved = await service.Notes.SaveAsync(note);
                    if (!saved.IsValid)
                        result.AddListErrorMessage(saved.ListErrorMessage);
                    return saved.Entity?.NoteId ?? Guid.Empty;
                });
            if (!result.IsValid || noteId == Guid.Empty)
                throw new InvalidOperationException(result.ErrorMessage);

            var catalog = await service.Notes.GetAsync(noteId);
            if (!catalog.IsValid || catalog.Entity == null || catalog.Entity.Description == text)
                return;
            catalog.Entity.Description = text;
            using (KntHistoryOrigin.Begin(EnumHistoryOrigin.KNote))
            {
                var saved = await service.Notes.SaveAsync(catalog.Entity);
                if (!saved.IsValid)
                    throw new InvalidOperationException(saved.ErrorMessage);
            }
        }
        catch (Exception ex)
        {
            service.Logger?.LogWarning(ex, "KNote Atlas: the catalog of the knowledge base could not be written.");
        }
    }

    /// <summary>The settings of the knowledge base (K36); the defaults if there are none or they can't be read.</summary>
    public static async Task<KnowledgeSettingsDto> ReadSettingsAsync(IKntService service)
    {
        var res = await service.Repository.SystemValues.GetAsync(KntConst.AiScope, KntConst.AiKnowledgeSettingsKey);
        KnowledgeSettingsDto settings = null;
        try
        {
            var value = res.IsValid ? res.Entity?.Value : null;
            if (!string.IsNullOrWhiteSpace(value))
                settings = JsonSerializer.Deserialize<KnowledgeSettingsDto>(value, JsonOptions);
        }
        catch (JsonException)
        {
            settings = null;
        }
        return KnowledgeRules.Normalized(settings);
    }

    public static async Task<Result> WriteSettingsAsync(IKntService service, KnowledgeSettingsDto settings)
    {
        var value = JsonSerializer.Serialize(settings, JsonOptions);
        var resStored = await service.Repository.SystemValues.GetAsync(KntConst.AiScope, KntConst.AiKnowledgeSettingsKey);
        var stored = resStored.IsValid ? resStored.Entity : null;
        return stored != null
            ? await service.Repository.SystemValues.UpdateAsync(new SystemValueDto
            {
                SystemValueId = stored.SystemValueId, Scope = KntConst.AiScope, Key = KntConst.AiKnowledgeSettingsKey, Value = value
            })
            : await service.Repository.SystemValues.AddAsync(new SystemValueDto
            {
                SystemValueId = Guid.NewGuid(), Scope = KntConst.AiScope, Key = KntConst.AiKnowledgeSettingsKey, Value = value
            });
    }
}
