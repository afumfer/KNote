using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;
using Microsoft.Extensions.Logging;

namespace KNote.Service.ServicesCommands;

// The context KNote Atlas gives the AI (stage 1, chapters 19–21): the windows of the profile, the glossary and the task
// instructions (any user), the creation of their notes (ProjectManager) and what the AI receives (Staff). See
// KntAtlasNotes and AiPromptComposer.

[KntAuthorize(EnumRoles.Guest)]
public class KntAtlasContextGetProfileInfoAsyncCommand : KntCommandServiceBase<Result<AtlasProfileInfoDto>>
{
    public KntAtlasContextGetProfileInfoAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<AtlasProfileInfoDto>> Execute()
    {
        var result = new Result<AtlasProfileInfoDto>();
        var info = new AtlasProfileInfoDto { MaxWords = AiPromptComposer.MaxProfileWords };
        result.Entity = info;

        var notes = await KntAtlasNotes.FindAsync(Service, KntConst.ProfileTag, result);
        if (notes.Count == 0)
            return result;
        var note = (await Service.Notes.GetAsync(notes[0].NoteId)).Entity;
        info.Note = KntAtlasNotes.Ref(notes[0]);
        info.Words = AtlasMarkdown.CountWords(AtlasMarkdown.Clean(KntAtlasNotes.Text(Service, note)));
        if (info.Words > info.MaxWords)
            info.Notices.Add($"The profile has {info.Words} words: the AI receives only the first {info.MaxWords}.");
        if (notes.Count > 1)
            info.Notices.Add($"There are {notes.Count} profiles: KNote uses the oldest one, #{notes[0].NoteNumber}.");
        return result;
    }
}

[KntAuthorize(EnumRoles.ProjectManager)]
public class KntAtlasContextCreateProfileAsyncCommand : KntCommandServiceBase<Result<NoteDto>>
{
    public KntAtlasContextCreateProfileAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<NoteDto>> Execute()
    {
        var result = new Result<NoteDto>();
        result.Entity = await AtlasContextNotes.ProfileAsync(Service, result);
        return result;
    }
}

[KntAuthorize(EnumRoles.ProjectManager)]
public class KntAtlasContextFillProfileFoldersAndTypesAsyncCommand : KntCommandServiceBase<Result<NoteDto>>
{
    public KntAtlasContextFillProfileFoldersAndTypesAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<NoteDto>> Execute()
    {
        var result = new Result<NoteDto>();
        var note = await AtlasContextNotes.ProfileAsync(Service, result);
        if (note == null)
            return result;
        if (string.Equals(note.GetContentTypeExt().ForDescription, "html", StringComparison.OrdinalIgnoreCase))
        {
            result.AddErrorMessage("The profile is written in HTML: folders and types can only be filled in a profile in Markdown.");
            return result;
        }

        var resFolders = await Service.Folders.GetAllAsync();
        var resTypes = await Service.NoteTypes.GetAllAsync();
        if (!resFolders.IsValid || !resTypes.IsValid)
        {
            result.AddListErrorMessage(resFolders.ListErrorMessage);
            result.AddListErrorMessage(resTypes.ListErrorMessage);
            return result;
        }

        // The folders of the first two levels, in the order of the tree, without KNote's own ones.
        var folders = resFolders.Entity.Where(f => !KntConst.SystemFolderNames.Contains(f.Name)).ToList();
        var children = folders.ToLookup(f => f.ParentId);
        var folderLines = new List<string>();
        foreach (var root in children[null].OrderBy(f => f.Order).ThenBy(f => f.Name))
        {
            folderLines.Add($"- {root.Name}:");
            folderLines.AddRange(children[root.FolderId].OrderBy(f => f.Order).ThenBy(f => f.Name).Select(f => $"- {root.Name} › {f.Name}:"));
        }

        // The note types with notes, without KNote's own ones (their names start with @).
        var typeLines = new List<string>();
        foreach (var type in resTypes.Entity.Where(t => !(t.Name ?? "").StartsWith('@')).OrderBy(t => t.Name))
        {
            var resNotes = await Service.Notes.GetFilterMinimalAsync(new NotesFilterDto
            {
                NoteTypeId = type.NoteTypeId,
                PageIdentifier = new PageIdentifier { PageNumber = 1, PageSize = 1 }
            });
            if (resNotes.IsValid && resNotes.Entity.Count > 0)
                typeLines.Add($"- {type.Name}:");
        }

        var text = AtlasMarkdown.AddMissingLines(note.Description, AtlasTemplates.FoldersSection, folderLines);
        text = AtlasMarkdown.AddMissingLines(text, AtlasTemplates.NoteTypesSection, typeLines);
        if (text == note.Description)
        {
            result.Entity = note;
            return result;
        }

        note.Description = text;
        var resSave = await Service.Notes.SaveAsync(note);
        if (!resSave.IsValid)
            result.AddListErrorMessage(resSave.ListErrorMessage);
        result.Entity = resSave.Entity;
        return result;
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntAtlasContextGetGlossaryInfoAsyncCommand : KntCommandServiceBase<Result<AtlasGlossaryInfoDto>>
{
    public KntAtlasContextGetGlossaryInfoAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<AtlasGlossaryInfoDto>> Execute()
    {
        var result = new Result<AtlasGlossaryInfoDto>();
        var info = new AtlasGlossaryInfoDto();
        result.Entity = info;

        var notes = await KntAtlasNotes.FindAsync(Service, KntConst.GlossaryTag, result);
        if (notes.Count == 0)
            return result;
        var note = (await Service.Notes.GetAsync(notes[0].NoteId)).Entity;
        var (terms, issues) = GlossaryTable.Parse(KntAtlasNotes.Text(Service, note));
        info.Note = KntAtlasNotes.Ref(notes[0]);
        info.Terms = terms.Count;
        info.Issues = issues;
        if (notes.Count > 1)
            info.Notices.Add($"There are {notes.Count} glossaries: KNote uses the oldest one, #{notes[0].NoteNumber}.");
        return result;
    }
}

// The terms of the glossary that appear in some texts (GlossaryTable.Find): a note the AI reads, or the terms it looks up.
[KntAuthorize(EnumRoles.Guest)]
public class KntAtlasContextFindGlossaryTermsAsyncCommand : KntCommandServiceBase<List<string>, Result<List<GlossaryTermDto>>>
{
    public KntAtlasContextFindGlossaryTermsAsyncCommand(IKntService service, List<string> texts) : base(service, texts)
    {
    }

    public override async Task<Result<List<GlossaryTermDto>>> Execute()
    {
        var result = new Result<List<GlossaryTermDto>>(new List<GlossaryTermDto>());
        var glossary = await KntAtlasNotes.FindFirstAsync(Service, KntConst.GlossaryTag, result);
        if (result.IsValid && glossary != null)
            result.Entity = GlossaryTable.Find(GlossaryTable.Parse(KntAtlasNotes.Text(Service, glossary)).Terms, Param);
        return result;
    }
}

[KntAuthorize(EnumRoles.ProjectManager)]
public class KntAtlasContextCreateGlossaryAsyncCommand : KntCommandServiceBase<Result<NoteDto>>
{
    public KntAtlasContextCreateGlossaryAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<NoteDto>> Execute()
    {
        var result = new Result<NoteDto>();
        result.Entity = await KntAtlasNotes.EnsureSingleAsync(Service, KntConst.GlossaryTag,
            "KNote Atlas: the glossary of the repository (one note).", KntConst.GlossaryTopic, GlossaryTable.Template, result);
        return result;
    }
}

// The terms proposed for the glossary that wait (stage 5, K22), as the glossary: for any user.
[KntAuthorize(EnumRoles.Guest)]
public class KntAtlasContextGetGlossaryProposalsAsyncCommand : KntCommandServiceBase<Result<List<GlossaryProposalDto>>>
{
    public KntAtlasContextGetGlossaryProposalsAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<List<GlossaryProposalDto>>> Execute() =>
        new Result<List<GlossaryProposalDto>>(await KntGlossaryProposals.WaitingAsync(Service));
}

// A proposal accepted (K23), as proposed or as the person changed it: a row after the last one of the glossary (created, if there is none)
// or, of a variant whose term is there, the variant in its row. Saved as the change of who accepts it. The ones left.
[KntAuthorize(EnumRoles.ProjectManager)]
public class KntAtlasContextAcceptGlossaryProposalAsyncCommand : KntCommandServiceBase<GlossaryProposalAcceptDto, Result<List<GlossaryProposalDto>>>
{
    public KntAtlasContextAcceptGlossaryProposalAsyncCommand(IKntService service, GlossaryProposalAcceptDto proposal) : base(service, proposal)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (string.IsNullOrWhiteSpace(Param?.Key))
            result.AddErrorMessage(KntGlossaryTexts.Required);
        else if (Param.Term != null && GlossaryProposalRules.TermError(Param.Term) is string error)
            result.AddErrorMessage(error);
        return result;
    }

    public override async Task<Result<List<GlossaryProposalDto>>> Execute()
    {
        var result = new Result<List<GlossaryProposalDto>>();
        var proposal = (await KntGlossaryProposals.WaitingAsync(Service)).FirstOrDefault(p => p.Key == Param.Key);
        if (proposal == null)
        {
            result.AddErrorMessage(KntGlossaryTexts.NotThere);
            return result;
        }
        var term = GlossaryProposalRules.Clean(Param.Term ?? proposal.Term);
        var meaning = GlossaryProposalRules.Meaning(Param.Meaning ?? proposal.Meaning);
        var others = GlossaryProposalRules.Variants(string.Join(",", Param.AlsoWrittenAs ?? proposal.AlsoWrittenAs));

        await KntGlossaryProposals.WriteAsync(Service, glossary =>
        {
            if (GlossaryTable.Has(glossary, term))
                return (null, KntGlossaryTexts.AlreadyThere(term));
            if (proposal.VariantOf != null && GlossaryTable.AddVariant(glossary, proposal.VariantOf, term) is string withVariant)
                return (withVariant, null);
            var row = new GlossaryTermDto
            {
                Term = proposal.VariantOf ?? term, Meaning = meaning,
                AlsoWrittenAs = proposal.VariantOf == null ? others : others.Prepend(term).ToList()
            };
            return meaning.Length == 0 ? (null, KntGlossaryTexts.MeaningRequired(row.Term)) : (GlossaryTable.Append(glossary, row), null);
        }, result);
        if (!result.IsValid)
            return result;

        // Accepted with another term: the one proposed is not proposed again.
        if (!await KntGlossaryProposals.RemoveAsync(Service, proposal.Key, dismiss: GlossaryProposalRules.Key(term) != proposal.Key))
            Service.Logger?.LogWarning("KNote Atlas: the term «{term}» is in the glossary but could not be taken out of the proposed ones.", term);
        result.Entity = await KntGlossaryProposals.WaitingAsync(Service);
        return result;
    }
}

// A proposal dismissed (K23), by its key: the AI doesn't propose it again. The ones left.
[KntAuthorize(EnumRoles.ProjectManager)]
public class KntAtlasContextDismissGlossaryProposalAsyncCommand : KntCommandServiceBase<string, Result<List<GlossaryProposalDto>>>
{
    public KntAtlasContextDismissGlossaryProposalAsyncCommand(IKntService service, string key) : base(service, key)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (string.IsNullOrWhiteSpace(Param))
            result.AddErrorMessage(KntGlossaryTexts.Required);
        return result;
    }

    public override async Task<Result<List<GlossaryProposalDto>>> Execute()
    {
        var result = new Result<List<GlossaryProposalDto>>();
        if ((await KntGlossaryProposals.WaitingAsync(Service)).All(p => p.Key != Param))
            result.AddErrorMessage(KntGlossaryTexts.NotThere);
        else if (!await KntGlossaryProposals.RemoveAsync(Service, Param, dismiss: true))
            result.AddErrorMessage(KntGlossaryTexts.Busy);
        else
            result.Entity = await KntGlossaryProposals.WaitingAsync(Service);
        return result;
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntAtlasContextGetTaskPromptsAsyncCommand : KntCommandServiceBase<Result<List<AtlasTaskPromptStatusDto>>>
{
    public KntAtlasContextGetTaskPromptsAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<List<AtlasTaskPromptStatusDto>>> Execute()
    {
        var result = new Result<List<AtlasTaskPromptStatusDto>>();
        result.Entity = new List<AtlasTaskPromptStatusDto>();

        foreach (var task in AiTaskCatalog.Tasks)
        {
            var prompts = await KntAtlasNotes.FindTaskPromptsAsync(Service, task, result);
            var active = prompts.Where(p => p.Active).ToList();
            var used = active.FirstOrDefault();
            var status = new AtlasTaskPromptStatusDto
            {
                TaskKey = task.Key,
                TaskName = task.Name,
                State = used == null ? EnumAtlasTaskPromptState.Default
                    : used.Replaces ? EnumAtlasTaskPromptState.Replaced
                    : EnumAtlasTaskPromptState.Added,
                Note = KntAtlasNotes.Ref((used ?? prompts.FirstOrDefault())?.Note)
            };
            if (active.Count > 1)
                status.Notices.Add($"The task «{task.Name}» has {active.Count} active notes: KNote uses the oldest one, #{used.Note.NoteNumber}.");
            result.Entity.Add(status);
        }
        return result;
    }
}

[KntAuthorize(EnumRoles.ProjectManager)]
public class KntAtlasContextCustomizeTaskAsyncCommand : KntCommandServiceBase<string, Result<NoteDto>>
{
    public KntAtlasContextCustomizeTaskAsyncCommand(IKntService service, string taskKey) : base(service, taskKey)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (AiTaskCatalog.Find(Param) == null)
            result.AddErrorMessage($"«{Param}» is not a task of KNote Atlas.");
        return result;
    }

    public override async Task<Result<NoteDto>> Execute()
    {
        var result = new Result<NoteDto>();
        result.Entity = await KntAtlasNotes.EnsureTaskPromptAsync(Service, AiTaskCatalog.Find(Param), result);
        return result;
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntAtlasContextComposeAsyncCommand : KntCommandServiceBase<AiComposeRequestDto, Result<AiComposedPromptDto>>
{
    public KntAtlasContextComposeAsyncCommand(IKntService service, AiComposeRequestDto request) : base(service, request)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null || AiTaskCatalog.Find(Param.TaskKey) == null)
            result.AddErrorMessage($"«{Param?.TaskKey}» is not a task of KNote Atlas.");
        return result;
    }

    public override async Task<Result<AiComposedPromptDto>> Execute()
    {
        var result = new Result<AiComposedPromptDto>();
        var task = AiTaskCatalog.Find(Param.TaskKey);

        var user = await Service.GetCurrentUserAsync();
        var role = await Service.GetCurrentUserRoleAsync();

        var profile = await KntAtlasNotes.FindFirstAsync(Service, KntConst.ProfileTag, result);
        var glossary = await KntAtlasNotes.FindFirstAsync(Service, KntConst.GlossaryTag, result);
        var prompt = (await KntAtlasNotes.FindTaskPromptsAsync(Service, task, result)).FirstOrDefault(p => p.Active);
        if (!result.IsValid)
            return result;

        var terms = glossary == null
            ? new List<GlossaryTermDto>()
            : GlossaryTable.Find(GlossaryTable.Parse(KntAtlasNotes.Text(Service, glossary)).Terms, Param.Texts);

        result.Entity = AiPromptComposer.Compose(new AiPromptComposer.Parts
        {
            Task = task,
            RepositoryName = Service.RepositoryRef?.Name,
            UserName = string.IsNullOrWhiteSpace(user?.FullName) ? user?.UserName ?? Service.UserIdentityName : user.FullName,
            Role = role,
            Today = DateTime.Today,
            InstructionsOverride = Param.InstructionsOverride,
            TaskPromptText = prompt == null ? null : KntAtlasNotes.Text(Service, prompt.Note),
            TaskPromptReplaces = prompt?.Replaces ?? false,
            TaskPromptNoteNumber = prompt?.Note.NoteNumber,
            ProfileText = profile == null ? null : KntAtlasNotes.Text(Service, profile),
            ProfileNoteNumber = profile?.NoteNumber,
            GlossaryTerms = terms,
            GlossaryNoteNumber = glossary?.NoteNumber,
            CitationMark = await KntCitationMark.ReadAsync(Service)
        });
        return result;
    }
}

// The profile: the one there is, or a new one with its template.
internal static class AtlasContextNotes
{
    public static Task<NoteDto> ProfileAsync(IKntService service, ResultBase result) =>
        KntAtlasNotes.EnsureSingleAsync(service, KntConst.ProfileTag, "KNote Atlas: the profile of the repository (one note).",
            KntConst.ProfileTopic, AtlasTemplates.Profile, result);
}
