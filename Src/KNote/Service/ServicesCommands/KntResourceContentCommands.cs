using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Service.Jobs;
using KNote.Service.Resources;

namespace KNote.Service.ServicesCommands;

[KntAuthorize(EnumRoles.Staff)]
public class KntResourceContentGetPhotoContextAsyncCommand : KntCommandServiceBase<Guid, Result<PhotoDescriptionContextDto>>
{
    public KntResourceContentGetPhotoContextAsyncCommand(IKntService service, Guid resourceId) : base(service, resourceId)
    {

    }

    public override async Task<Result<PhotoDescriptionContextDto>> Execute()
    {
        var result = new Result<PhotoDescriptionContextDto>();

        var (resource, note) = await KntResourceContent.GetDescribableAsync(Service, Param, result);
        if (!result.IsValid)
            return result;
        if (!AiPhotoRules.IsPhoto(resource))
        {
            result.AddErrorMessage(ServiceTexts.ResourceContent_ItIsNotAPhotoKNote);
            return result;
        }
        if (resource.DescriptionByUser)
        {
            result.AddErrorMessage(ServiceTexts.ResourceContent_ItsDescriptionIsLockedTheAI);
            return result;
        }

        // Its file: read where it is (ContentArrayBytes, from the database or the folder of the resources).
        Service.Notes.UtilManageResourceContent(resource);
        if (resource.ContentArrayBytes == null || resource.ContentArrayBytes.Length == 0)
        {
            result.AddError(KntErrorCodes.FileNotAvailable, AiPhotoRules.FileNotAvailableMessage);
            return result;
        }
        resource.LoadedDescription = resource.Description;

        var text = note.Description ?? "";
        if (string.Equals(note.GetContentTypeExt().ForDescription, "html", StringComparison.OrdinalIgnoreCase))
            text = Service.Notes.UtilHtmlToMarkdown(text);

        var others = await Repository.Notes.GetResourcesAsync(note.NoteId);
        result.Entity = new PhotoDescriptionContextDto
        {
            Resource = resource,
            NoteTopic = note.Topic,
            NoteText = AiPhotoRules.NoteText(text),
            PersonDescriptions = AiPhotoRules.PersonDescriptions((others.Entity ?? new()).Where(r => r.ResourceId != resource.ResourceId)),
            PhotoDescription = AiPhotoRules.PhotoDescription(resource)
        };
        return result;
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntResourceContentSaveAiDescriptionAsyncCommand : KntCommandServiceBase<AiDescriptionSaveDto, Result<ResourceInfoDto>>
{
    public KntResourceContentSaveAiDescriptionAsyncCommand(IKntService service, AiDescriptionSaveDto description) : base(service, description)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null || Param.ResourceId == Guid.Empty)
            result.AddErrorMessage(ServiceTexts.ResourceContent_TheResourceIsRequired);
        else if (string.IsNullOrWhiteSpace(Param.Model))
            result.AddErrorMessage(ServiceTexts.ResourceContent_TheModelThatWroteTheDescription);
        else if (string.IsNullOrEmpty(AiPhotoRules.CleanDescription(Param.Description)))
            result.AddErrorMessage(ServiceTexts.ResourceContent_TheAIGaveNoDescription);
        return result;
    }

    public override async Task<Result<ResourceInfoDto>> Execute()
    {
        var result = new Result<ResourceInfoDto>();

        var (_, note) = await KntResourceContent.GetDescribableAsync(Service, Param.ResourceId, result);
        if (!result.IsValid)
            return result;

        var written = await Repository.Notes.SaveResourceAiDescriptionAsync(Param.ResourceId,
            AiPhotoRules.CleanDescription(Param.Description), Param.Model.Trim(), Param.ExpectedDescription, Param.ExpectedName);
        if (!written.IsValid)
        {
            result.AddErrors(written);
            return result;
        }
        if (!written.Entity)
        {
            result.AddErrorMessage(ServiceTexts.ResourceContent_ItsDescriptionChangedOrWasLocked);
            return result;
        }

        // Its fragment of the semantic index changes; the note itself doesn't (nor its date).
        await KntSemanticIndexer.MarkStaleAsync(Service, note.NoteId);

        var saved = await Repository.Notes.GetResourceAsync(Param.ResourceId);
        var info = saved.Entity.GetSimpleDto<ResourceInfoDto>();
        info.ContentBase64 = null;
        info.LoadedDescription = info.Description;
        (info.RelativeUrl, info.FullUrl) = Service.Notes.UtilGetResourceUrls(saved.Entity);
        result.Entity = info;
        return result;
    }
}

[KntAuthorize(EnumRoles.Guest)]
public class KntResourceContentGetProcessingStatusAsyncCommand : KntCommandServiceBase<Result<ResourceProcessingStatusDto>>
{
    public KntResourceContentGetProcessingStatusAsyncCommand(IKntService service) : base(service)
    {

    }

    public override async Task<Result<ResourceProcessingStatusDto>> Execute()
    {
        var result = new Result<ResourceProcessingStatusDto>();

        var resources = await KntResourceContent.GetResourcesToDescribeAsync(Service, result);
        if (!result.IsValid)
            return result;

        var states = await KntResourceContent.GetTextStatesAsync(Service, result);
        if (!result.IsValid)
            return result;

        var scanned = await KntResourceContent.GetScannedDocumentsAsync(Service, states, result);
        if (!result.IsValid)
            return result;

        var counts = ResourceProcessingRules.Count(resources);
        var state = await KntResourceProcessingState.ReadAsync(Service);
        result.Entity = new ResourceProcessingStatusDto
        {
            PendingPhotos = counts.PendingPhotos,
            PersonPhotos = counts.PersonPhotos,
            PendingDocuments = counts.PendingDocuments,
            PersonDocuments = counts.PersonDocuments,
            DocumentsToRead = ResourceProcessingRules.DocumentsToRead(states).Count,
            PendingPages = scanned.Sum(d => d.PendingPages.Count),
            OcrPages = scanned.Sum(d => d.OcrPages.Count),
            ScannedDocuments = scanned.Count,
            LastRunDateTime = state?.LastRunDateTime,
            SecondsPerPhoto = state?.SecondsPerPhoto,
            SecondsPerDocument = state?.SecondsPerDocument,
            SecondsPerPage = state?.SecondsPerPage
        };
        return result;
    }
}

[KntAuthorize(EnumRoles.Admin)]
public class KntResourceContentPrepareProcessingAsyncCommand : KntCommandServiceBase<ResourceProcessingOptionsDto, Result<ResourceProcessingPlanDto>>
{
    public KntResourceContentPrepareProcessingAsyncCommand(IKntService service, ResourceProcessingOptionsDto options) : base(service, options)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null || !Param.Any)
            result.AddErrorMessage(ServiceTexts.ResourceContent_ChooseWhatToProcess);
        return result;
    }

    public override async Task<Result<ResourceProcessingPlanDto>> Execute()
    {
        var result = new Result<ResourceProcessingPlanDto>();

        var resources = await KntResourceContent.GetResourcesToDescribeAsync(Service, result);
        if (!result.IsValid)
            return result;
        // The documents not read yet are read for their summaries and for their scanned pages (4.5).
        var states = Param.Documents || Param.ScannedPages ? await KntResourceContent.GetTextStatesAsync(Service, result) : new List<ResourceTextDto>();
        if (!result.IsValid)
            return result;

        var (describe, summarize, lockThem) = ResourceProcessingRules.Plan(resources, Param);
        var plan = new ResourceProcessingPlanDto
        {
            PhotosToDescribe = describe,
            DocumentsToSummarize = summarize,
            DocumentsToRead = ResourceProcessingRules.DocumentsToRead(states),
            ReplacePersonDescriptions = Param.PersonDescriptions == EnumPersonDescriptions.Replace
        };

        // Kept as they are: only if nobody changed them meanwhile (a conditional write, as the AI's descriptions).
        foreach (var resource in lockThem)
        {
            var locked = await Repository.Notes.LockResourceDescriptionAsync(resource.ResourceId, resource.Description);
            if (locked.IsValid && locked.Entity)
                plan.Locked++;
        }

        result.Entity = plan;
        return result;
    }
}

[KntAuthorize(EnumRoles.Admin)]
public class KntResourceContentSaveProcessingRunAsyncCommand : KntCommandServiceBase<ResourceProcessingRunDto, Result>
{
    public KntResourceContentSaveProcessingRunAsyncCommand(IKntService service, ResourceProcessingRunDto run) : base(service, run)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null || Param.PhotosDescribed < 0 || Param.PhotoSeconds < 0 || Param.DocumentsSummarized < 0 || Param.DocumentSeconds < 0
            || Param.PagesTranscribed < 0 || Param.PageSeconds < 0)
            result.AddErrorMessage(ServiceTexts.ResourceContent_TheRunIsNotValid);
        return result;
    }

    public override async Task<Result> Execute()
    {
        // The pace changes only with a run that described something: a canceled one at the first photo says nothing.
        var state = await KntResourceProcessingState.ReadAsync(Service) ?? new ResourceProcessingStateDto();
        state.LastRunDateTime = DateTime.Now;
        state.SecondsPerPhoto = ResourceProcessingRules.Pace(Param.PhotosDescribed, Param.PhotoSeconds) ?? state.SecondsPerPhoto;
        state.SecondsPerDocument = ResourceProcessingRules.Pace(Param.DocumentsSummarized, Param.DocumentSeconds) ?? state.SecondsPerDocument;
        state.SecondsPerPage = ResourceProcessingRules.Pace(Param.PagesTranscribed, Param.PageSeconds) ?? state.SecondsPerPage;
        return await KntResourceProcessingState.WriteAsync(Service, state);
    }
}

// KNote Atlas, stage 3a (A4): the run of the maintenance of the photos and the documents (ResourcesMaintenanceJob), Staff: the same as
// «Process pending resources» (whose preparing and keeping the pace are Admin), only with the job on in the repository and its lease in
// this installation, so it does nothing outside the engine. Its steps go inside KntAuthorizationBypass; the descriptions written by people
// are never replaced (PersonDescriptions = Skip, whatever comes).
[KntAuthorize(EnumRoles.Staff)]
public class KntResourceContentPrepareMaintenanceAsyncCommand : KntCommandServiceBase<ResourceProcessingOptionsDto, Result<ResourceProcessingPlanDto>>
{
    public KntResourceContentPrepareMaintenanceAsyncCommand(IKntService service, ResourceProcessingOptionsDto options) : base(service, options)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null || !Param.Any)
            result.AddErrorMessage(ServiceTexts.ResourceContent_ChooseWhatToProcess);
        return result;
    }

    public override async Task<Result<ResourceProcessingPlanDto>> Execute()
    {
        if (await ResourcesMaintenance.CannotMaintainAsync(Service) is string reason)
        {
            var refused = new Result<ResourceProcessingPlanDto>();
            refused.AddErrorMessage(reason);
            return refused;
        }

        Param.PersonDescriptions = EnumPersonDescriptions.Skip;
        using var bypass = KntAuthorizationBypass.Begin(Service, "the maintenance of the photos and the documents (ResourcesMaintenance)");
        return await Service.ResourceContent.PrepareProcessingAsync(Param);
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntResourceContentSaveMaintenanceRunAsyncCommand : KntCommandServiceBase<ResourceProcessingRunDto, Result>
{
    public KntResourceContentSaveMaintenanceRunAsyncCommand(IKntService service, ResourceProcessingRunDto run) : base(service, run)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null)
            result.AddErrorMessage(ServiceTexts.ResourceContent_TheRunIsNotValid);
        return result;
    }

    public override async Task<Result> Execute()
    {
        if (await ResourcesMaintenance.CannotMaintainAsync(Service) is string reason)
        {
            var refused = new Result();
            refused.AddErrorMessage(reason);
            return refused;
        }

        using var bypass = KntAuthorizationBypass.Begin(Service, "the maintenance of the photos and the documents (ResourcesMaintenance)");
        return await Service.ResourceContent.SaveProcessingRunAsync(Param);
    }
}

// KNote Atlas, stage 4 (4.5): the scanned documents with pages pending of a transcription, of the repository or one of them.
[KntAuthorize(EnumRoles.Staff)]
public class KntResourceContentGetScannedDocumentsAsyncCommand : KntCommandServiceBase<Guid?, Result<List<ScannedDocumentDto>>>
{
    public KntResourceContentGetScannedDocumentsAsyncCommand(IKntService service, Guid? resourceId) : base(service, resourceId)
    {

    }

    public override async Task<Result<List<ScannedDocumentDto>>> Execute()
    {
        var result = new Result<List<ScannedDocumentDto>>();

        List<ResourceTextDto> states;
        if (Param is Guid resourceId)
        {
            await KntResourceContent.GetDescribableAsync(Service, resourceId, result);
            if (!result.IsValid)
                return result;
            var text = await Repository.Notes.GetResourceTextAsync(resourceId);
            if (!text.IsValid)
            {
                result.AddErrors(text);
                return result;
            }
            states = text.Entity == null ? new() : [text.Entity];
        }
        else
        {
            states = await KntResourceContent.GetTextStatesAsync(Service, result);
            if (!result.IsValid)
                return result;
        }

        result.Entity = await KntResourceContent.GetScannedDocumentsAsync(Service, states, result);
        return result;
    }
}

// KNote Atlas, stage 4 (D14, 4.7a): the text of a document for the assistant (read_document), whole: the one kept or, not read yet,
// read now and NOT kept (decided by the owner: the assistant only reads). Refused: one that can't be read, one whose file is not here.
[KntAuthorize(EnumRoles.Guest)]
public class KntResourceContentGetDocumentToReadAsyncCommand : KntCommandServiceBase<Guid, Result<ResourceTextDto>>
{
    public KntResourceContentGetDocumentToReadAsyncCommand(IKntService service, Guid resourceId) : base(service, resourceId)
    {

    }

    public override async Task<Result<ResourceTextDto>> Execute()
    {
        var result = new Result<ResourceTextDto>();

        var (resource, _) = await KntResourceContent.GetDescribableAsync(Service, Param, result);
        if (!result.IsValid)
            return result;
        var format = DocumentTextRules.FormatOf(resource.FileType, resource.Name);
        if (format == EnumDocumentFormat.None)
        {
            result.AddErrorMessage(ServiceTexts.ResourceContent_ItIsNotADocumentKNote);
            return result;
        }

        var kept = await Repository.Notes.GetResourceTextAsync(Param);
        if (!kept.IsValid)
        {
            result.AddErrors(kept);
            return result;
        }
        var text = kept.Entity;
        if (text == null || text.State == EnumExtractedState.NotRead)
        {
            if (Service.DocumentReader == null)
            {
                result.AddErrorMessage(ServiceTexts.ResourceContent_ThisInstallationCanTReadDocuments);
                return result;
            }
            using var content = KntDocuments.OpenContent(Service, resource);
            if (content == null)
            {
                result.AddError(KntErrorCodes.FileNotAvailable, AiDocumentRules.FileNotAvailableMessage);
                return result;
            }
            try
            {
                var pages = await Task.Run(() => Service.DocumentReader.Read(content, format));
                text = new ResourceTextDto
                {
                    ResourceId = resource.ResourceId, NoteId = resource.NoteId, Name = resource.Name, FileType = resource.FileType,
                    State = DocumentTextRules.StateOf(pages), Text = DocumentTextRules.Compose(pages, DocumentTextRules.IsPaged(format, pages.Count))
                };
            }
            catch (KntDocumentUnreadableException)
            {
                result.AddError(KntErrorCodes.Unreadable, AiDocumentRules.UnreadableMessage);
                return result;
            }
        }
        if (text.State == EnumExtractedState.Unreadable)
        {
            result.AddError(KntErrorCodes.Unreadable, AiDocumentRules.UnreadableMessage);
            return result;
        }

        result.Entity = text;
        return result;
    }
}

// KNote Atlas, stage 4 (D14, 4.7a): a page of a PDF drawn, for the assistant (view_document_pages), from its file without loading it whole.
[KntAuthorize(EnumRoles.Guest)]
public class KntResourceContentDrawDocumentPageAsyncCommand : KntCommandServiceBase<DocumentPageRequest, Result<ResourceThumbnailDto>>
{
    public KntResourceContentDrawDocumentPageAsyncCommand(IKntService service, DocumentPageRequest request) : base(service, request)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null || Param.ResourceId == Guid.Empty || Param.Page < 1)
            result.AddErrorMessage(ServiceTexts.ResourceContent_TheResourceAndThePageAre);
        return result;
    }

    public override async Task<Result<ResourceThumbnailDto>> Execute()
    {
        var result = new Result<ResourceThumbnailDto>();

        var (resource, _) = await KntResourceContent.GetDescribableAsync(Service, Param.ResourceId, result);
        if (!result.IsValid)
            return result;
        if (DocumentTextRules.FormatOf(resource.FileType, resource.Name) != EnumDocumentFormat.Pdf)
        {
            result.AddErrorMessage(ServiceTexts.ResourceContent_OnlyThePagesOfAPDF);
            return result;
        }
        if (Service.DocumentReader == null)
        {
            result.AddErrorMessage(ServiceTexts.ResourceContent_ThisInstallationCanTReadDocuments);
            return result;
        }
        using var content = KntDocuments.OpenContent(Service, resource);
        if (content == null)
        {
            result.AddError(KntErrorCodes.FileNotAvailable, AiDocumentRules.FileNotAvailableMessage);
            return result;
        }
        try
        {
            var image = await Task.Run(() => Service.DocumentReader.DrawPage(content, Param.Page, AiTranscriptionRules.PageImageSide));
            result.Entity = new ResourceThumbnailDto { ContentType = "image/jpeg", ContentBase64 = Convert.ToBase64String(image) };
        }
        catch (Exception ex) when (ex is KntDocumentUnreadableException or PlatformNotSupportedException)
        {
            result.AddErrorMessage(ex.Message);
        }
        return result;
    }
}

// KNote Atlas, stage 4 (D14, 4.7a): what was read of each document of a note (get_note_items): its state, its pages and the scanned
// ones still to transcribe, in the order of the resources. Not of KNote's own notes.
[KntAuthorize(EnumRoles.Guest)]
public class KntResourceContentGetNoteDocumentsAsyncCommand : KntCommandServiceBase<Guid, Result<List<DocumentReadDto>>>
{
    public KntResourceContentGetNoteDocumentsAsyncCommand(IKntService service, Guid noteId) : base(service, noteId)
    {

    }

    public override async Task<Result<List<DocumentReadDto>>> Execute()
    {
        var result = new Result<List<DocumentReadDto>>();

        var note = await Service.Notes.GetAsync(Param);
        if (!note.IsValid || note.Entity == null)
        {
            result.AddErrorMessage(ServiceTexts.SuggestedRelations_TheNoteDoesNotExist);
            return result;
        }
        if (KntConst.IsSystemNoteType(note.Entity.NoteTypeDto?.Name))
        {
            result.AddErrorMessage(ServiceTexts.ResourceContent_TheResourcesOfKNoteSOwn);
            return result;
        }

        result.Entity = (await KntDocuments.GetDocumentsAsync(Service, Param)).Select(d =>
        {
            var pages = DocumentTextRules.Pages(d.Text);
            return new DocumentReadDto
            {
                ResourceId = d.ResourceId, State = d.State, Pages = pages.Count, PagesToTranscribe = pages.Count(p => p.NeedsTranscription)
            };
        }).ToList();
        return result;
    }
}

// KNote Atlas, stage 4 (D14): a photo with its file, to draw its thumbnail in the search of photos.
[KntAuthorize(EnumRoles.Guest)]
public class KntResourceContentGetPhotoFileAsyncCommand : KntCommandServiceBase<Guid, Result<ResourceDto>>
{
    public KntResourceContentGetPhotoFileAsyncCommand(IKntService service, Guid resourceId) : base(service, resourceId)
    {

    }

    public override async Task<Result<ResourceDto>> Execute()
    {
        var result = new Result<ResourceDto>();

        var (resource, _) = await KntResourceContent.GetDescribableAsync(Service, Param, result);
        if (!result.IsValid)
            return result;
        if (!AiPhotoRules.IsPhoto(resource))
        {
            result.AddErrorMessage(ServiceTexts.ResourceContent_ItIsNotAPhotoPNG);
            return result;
        }

        Service.Notes.UtilManageResourceContent(resource);
        if (resource.ContentArrayBytes == null || resource.ContentArrayBytes.Length == 0)
        {
            result.AddError(KntErrorCodes.FileNotAvailable, AiPhotoRules.FileNotAvailableMessage);
            return result;
        }
        result.Entity = resource;
        return result;
    }
}

/// <summary>A page of a document (its number from 1).</summary>
public record DocumentPageRequest(Guid ResourceId, int Page);

// KNote Atlas, stage 4 (4.5): a scanned page drawn, to transcribe it. Refused: a page not pending, a file not here, a system that
// can't draw PDF pages.
[KntAuthorize(EnumRoles.Staff)]
public class KntResourceContentGetPageContextAsyncCommand : KntCommandServiceBase<DocumentPageRequest, Result<PageTranscriptionContextDto>>
{
    public KntResourceContentGetPageContextAsyncCommand(IKntService service, DocumentPageRequest request) : base(service, request)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null || Param.ResourceId == Guid.Empty || Param.Page < 1)
            result.AddErrorMessage(ServiceTexts.ResourceContent_TheResourceAndThePageAre);
        return result;
    }

    public override async Task<Result<PageTranscriptionContextDto>> Execute()
    {
        var result = new Result<PageTranscriptionContextDto>();

        var (resource, note) = await KntResourceContent.GetDescribableAsync(Service, Param.ResourceId, result);
        if (!result.IsValid)
            return result;
        if (DocumentTextRules.FormatOf(resource.FileType, resource.Name) != EnumDocumentFormat.Pdf)
        {
            result.AddErrorMessage(ServiceTexts.ResourceContent_OnlyThePagesOfAPDF2);
            return result;
        }
        var reader = Service.DocumentReader;
        if (reader == null)
        {
            result.AddErrorMessage(ServiceTexts.ResourceContent_ThisInstallationCanTReadDocuments);
            return result;
        }

        var text = await Repository.Notes.GetResourceTextAsync(Param.ResourceId);
        if (!text.IsValid)
        {
            result.AddErrors(text);
            return result;
        }
        var pages = DocumentTextRules.Pages(text.Entity?.Text);
        if (pages.FirstOrDefault(p => p.Number == Param.Page) is not { NeedsTranscription: true })
        {
            result.AddError(KntErrorCodes.NotPendingTranscription, AiTranscriptionRules.NotPendingMessage);
            return result;
        }

        using var content = KntDocuments.OpenContent(Service, resource);
        if (content == null)
        {
            result.AddError(KntErrorCodes.FileNotAvailable, AiDocumentRules.FileNotAvailableMessage);
            return result;
        }
        byte[] image;
        try
        {
            // Drawing takes a while: not in the caller's thread (ClientWin's UI).
            image = await Task.Run(() => reader.DrawPage(content, Param.Page, AiTranscriptionRules.PageImageSide));
        }
        catch (Exception ex) when (ex is KntDocumentUnreadableException or PlatformNotSupportedException)
        {
            result.AddErrorMessage(ex.Message);
            return result;
        }

        result.Entity = new PageTranscriptionContextDto
        {
            ResourceId = resource.ResourceId,
            NoteId = note.NoteId,
            FileName = resource.NameOut,
            Page = Param.Page,
            PagesCount = pages.Count,
            Image = image,
            ExpectedName = resource.Name
        };
        return result;
    }
}

// KNote Atlas, stage 4 (4.5): keeps the transcription of a scanned page, only if its file is the same and the page is still
// pending. Marks the note for the semantic index, without touching it (nor its date).
[KntAuthorize(EnumRoles.Staff)]
public class KntResourceContentSaveTranscriptionAsyncCommand : KntCommandServiceBase<PageTranscriptionSaveDto, Result<DocumentReadDto>>
{
    public KntResourceContentSaveTranscriptionAsyncCommand(IKntService service, PageTranscriptionSaveDto transcription) : base(service, transcription)
    {

    }

    public override Result ValidateParam()
    {
        var result = new Result();
        if (Param == null || Param.ResourceId == Guid.Empty || Param.Page < 1)
            result.AddErrorMessage(ServiceTexts.ResourceContent_TheResourceAndThePageAre);
        else if (Param.Text == null)
            result.AddErrorMessage(ServiceTexts.ResourceContent_TheTranscriptionIsRequiredEmptyFor);
        return result;
    }

    public override async Task<Result<DocumentReadDto>> Execute()
    {
        var result = new Result<DocumentReadDto>();

        var (_, note) = await KntResourceContent.GetDescribableAsync(Service, Param.ResourceId, result);
        if (!result.IsValid)
            return result;

        var (outcome, text) = await KntDocuments.SaveTranscriptionAsync(Service, Param.ResourceId, Param.Page,
            AiTranscriptionRules.CleanTranscription(Param.Text), Param.ExpectedName);
        switch (outcome)
        {
            case EnumTranscriptionSaveOutcome.NotPending:
                result.AddError(KntErrorCodes.NotPendingTranscription, AiTranscriptionRules.NotPendingMessage);
                return result;
            case EnumTranscriptionSaveOutcome.Changed:
                result.AddErrorMessage(ServiceTexts.ResourceContent_ItsFileWasReplacedWhileThe);
                return result;
        }

        // Its fragments of the semantic index change; the note itself doesn't (nor its date).
        await KntSemanticIndexer.MarkStaleAsync(Service, note.NoteId);

        var pages = DocumentTextRules.Pages(text.Text);
        result.Entity = new DocumentReadDto
        {
            ResourceId = Param.ResourceId,
            State = text.State,
            Pages = pages.Count,
            PagesToTranscribe = pages.Count(p => p.NeedsTranscription)
        };
        return result;
    }
}

[KntAuthorize(EnumRoles.Staff)]
public class KntResourceContentReadDocumentAsyncCommand : KntCommandServiceBase<Guid, Result<DocumentReadDto>>
{
    public KntResourceContentReadDocumentAsyncCommand(IKntService service, Guid resourceId) : base(service, resourceId)
    {

    }

    public override async Task<Result<DocumentReadDto>> Execute()
    {
        var result = new Result<DocumentReadDto>();

        var (resource, note) = await KntResourceContent.GetDescribableAsync(Service, Param, result);
        if (!result.IsValid)
            return result;
        if (!DocumentTextRules.IsDocument(resource))
        {
            result.AddErrorMessage(ServiceTexts.ResourceContent_ItIsNotADocumentKNote);
            return result;
        }

        var (outcome, read) = await KntDocuments.ReadAndSaveAsync(Service, Param);
        switch (outcome)
        {
            case EnumDocumentReadOutcome.NoReader:
                result.AddErrorMessage(ServiceTexts.ResourceContent_ThisInstallationCanTReadDocuments);
                return result;
            case EnumDocumentReadOutcome.NotAvailable:
                result.AddError(KntErrorCodes.FileNotAvailable, AiDocumentRules.FileNotAvailableMessage);
                return result;
            case EnumDocumentReadOutcome.Changed:
                result.AddErrorMessage(ServiceTexts.ResourceContent_ItsFileWasReplacedWhileIt);
                return result;
            case EnumDocumentReadOutcome.NotADocument:
                result.AddErrorMessage(ServiceTexts.ResourceContent_ItIsNotADocumentKNote);
                return result;
        }

        // Its fragments of the semantic index change; the note itself doesn't (nor its date).
        await KntSemanticIndexer.MarkStaleAsync(Service, note.NoteId);

        var pages = DocumentTextRules.Pages(read.Text);
        result.Entity = new DocumentReadDto
        {
            ResourceId = Param,
            State = read.State,
            Pages = pages.Count,
            PagesToTranscribe = pages.Count(p => p.NeedsTranscription)
        };
        return result;
    }
}

// KNote Atlas, stage 4 (4.4c): what the AI receives to summarize a document. A document not read yet is read first (without AI),
// and its text kept. Refused: a locked description, a document that can't be read, one whose file is not here, and a scanned
// one without text (its summary waits for its transcription, 4.5).
[KntAuthorize(EnumRoles.Staff)]
public class KntResourceContentGetDocumentContextAsyncCommand : KntCommandServiceBase<Guid, Result<DocumentSummaryContextDto>>
{
    public KntResourceContentGetDocumentContextAsyncCommand(IKntService service, Guid resourceId) : base(service, resourceId)
    {

    }

    public override async Task<Result<DocumentSummaryContextDto>> Execute()
    {
        var result = new Result<DocumentSummaryContextDto>();

        var (resource, note) = await KntResourceContent.GetDescribableAsync(Service, Param, result);
        if (!result.IsValid)
            return result;
        if (!DocumentTextRules.IsDocument(resource))
        {
            result.AddErrorMessage(ServiceTexts.ResourceContent_ItIsNotADocumentKNote);
            return result;
        }
        if (resource.DescriptionByUser)
        {
            result.AddErrorMessage(ServiceTexts.ResourceContent_ItsDescriptionIsLockedTheAI);
            return result;
        }

        var resText = await Repository.Notes.GetResourceTextAsync(Param);
        if (!resText.IsValid)
        {
            result.AddErrors(resText);
            return result;
        }
        var text = resText.Entity;
        if (text == null || text.State == EnumExtractedState.NotRead)
        {
            var (outcome, read) = await KntDocuments.ReadAndSaveAsync(Service, Param);
            switch (outcome)
            {
                case EnumDocumentReadOutcome.NotAvailable:
                    result.AddError(KntErrorCodes.FileNotAvailable, AiDocumentRules.FileNotAvailableMessage);
                    return result;
                case EnumDocumentReadOutcome.NoReader:
                    result.AddErrorMessage(ServiceTexts.ResourceContent_ThisInstallationCanTReadDocuments);
                    return result;
                case EnumDocumentReadOutcome.Changed:
                    result.AddErrorMessage(ServiceTexts.ResourceContent_ItsFileWasReplacedWhileIt2);
                    return result;
                case EnumDocumentReadOutcome.NotADocument:
                    result.AddErrorMessage(ServiceTexts.ResourceContent_ItIsNotADocumentKNote);
                    return result;
            }
            text = read;
            // Its fragments of the semantic index change; the note itself doesn't (nor its date).
            await KntSemanticIndexer.MarkStaleAsync(Service, note.NoteId);
        }
        if (text.State == EnumExtractedState.Unreadable)
        {
            result.AddError(KntErrorCodes.Unreadable, AiDocumentRules.UnreadableMessage);
            return result;
        }

        var paged = DocumentTextRules.IsPaged(DocumentTextRules.FormatOf(resource.FileType, resource.Name), text.Text);
        var documentText = AiDocumentRules.DocumentText(text.Text, paged);
        if (documentText.Length == 0)
        {
            if (text.State == EnumExtractedState.Partial)
                result.AddError(KntErrorCodes.NeedsTranscription, AiDocumentRules.NeedsTranscriptionMessage);
            else
                result.AddErrorMessage(DocumentTexts.NothingRead);
            return result;
        }

        var noteText = note.Description ?? "";
        if (string.Equals(note.GetContentTypeExt().ForDescription, "html", StringComparison.OrdinalIgnoreCase))
            noteText = Service.Notes.UtilHtmlToMarkdown(noteText);

        // Without its content (a document kept in the database may be of 200 MB).
        resource.ContentArrayBytes = null;
        var info = resource.GetSimpleDto<ResourceInfoDto>();
        info.ContentBase64 = null;
        info.LoadedDescription = resource.Description;
        result.Entity = new DocumentSummaryContextDto
        {
            Resource = info,
            NoteTopic = note.Topic,
            NoteText = AiPhotoRules.NoteText(noteText),
            PersonDescription = AiDocumentRules.PersonDescription(info),
            Pages = paged ? DocumentTextRules.Pages(text.Text).Count : 1,
            DocumentText = documentText
        };
        return result;
    }
}

/// <summary>The text read of a resource, its beginning only with a MaxLength (DocumentTextRules.Cut; 0: all of it).</summary>
public record DocumentTextRequest(Guid ResourceId, int MaxLength);

[KntAuthorize(EnumRoles.Guest)]
public class KntResourceContentGetDocumentTextAsyncCommand : KntCommandServiceBase<DocumentTextRequest, Result<ResourceTextDto>>
{
    public KntResourceContentGetDocumentTextAsyncCommand(IKntService service, DocumentTextRequest request) : base(service, request)
    {

    }

    public override async Task<Result<ResourceTextDto>> Execute()
    {
        var result = new Result<ResourceTextDto>();

        await KntResourceContent.GetDescribableAsync(Service, Param.ResourceId, result);
        if (!result.IsValid)
            return result;

        var text = await Repository.Notes.GetResourceTextAsync(Param.ResourceId);
        if (!text.IsValid)
        {
            result.AddErrors(text);
            return result;
        }

        var entity = text.Entity;
        // Not read: no text (null), and no pages.
        if (entity?.Text != null)
            (entity.Text, entity.PagesShown, entity.PagesCount) = DocumentTextRules.Cut(entity.Text, Param.MaxLength);
        result.Entity = entity;
        return result;
    }
}

// What both commands check: the resource exists and is not of one of KNote's own notes (sessions, chat room...).
internal static class KntResourceContent
{
    // The resources the AI could describe, of the notes that are not KNote's own.
    public static async Task<List<ResourceInfoDto>> GetResourcesToDescribeAsync(IKntService service, ResultBase result)
    {
        var excluded = await KntSystemNotes.GetSystemNoteTypeIdsAsync(service.Repository);
        var resources = await service.Repository.Notes.GetResourcesToDescribeAsync(excluded);
        if (!resources.IsValid)
            result.AddErrors(resources);
        return resources.Entity ?? new List<ResourceInfoDto>();
    }

    // What was read of each resource of the notes that are not KNote's own, without its text.
    public static async Task<List<ResourceTextDto>> GetTextStatesAsync(IKntService service, ResultBase result)
    {
        var excluded = await KntSystemNotes.GetSystemNoteTypeIdsAsync(service.Repository);
        var states = await service.Repository.Notes.GetResourceTextStatesAsync(excluded);
        if (!states.IsValid)
            result.AddErrors(states);
        return states.Entity ?? new List<ResourceTextDto>();
    }

    // The PDF of those states with pages pending of a transcription (reading the text of each one that has them).
    public static async Task<List<ScannedDocumentDto>> GetScannedDocumentsAsync(IKntService service, IEnumerable<ResourceTextDto> states, ResultBase result)
    {
        var texts = new List<ResourceTextDto>();
        foreach (var state in states.Where(s => s.State == EnumExtractedState.Partial
            && DocumentTextRules.FormatOf(s.FileType, s.Name) == EnumDocumentFormat.Pdf))
        {
            var text = state.Text != null ? new Result<ResourceTextDto> { Entity = state } : await service.Repository.Notes.GetResourceTextAsync(state.ResourceId);
            if (!text.IsValid)
            {
                result.AddErrors(text);
                return new List<ScannedDocumentDto>();
            }
            if (text.Entity != null)
                texts.Add(text.Entity);
        }
        return ResourceProcessingRules.ScannedDocuments(texts);
    }

    public static async Task<(ResourceDto Resource, NoteDto Note)> GetDescribableAsync(IKntService service, Guid resourceId, ResultBase result)
    {
        var resource = await service.Repository.Notes.GetResourceAsync(resourceId);
        if (!resource.IsValid || resource.Entity == null)
        {
            result.AddErrorMessage(ServiceTexts.ResourceContent_TheResourceDoesNotExist);
            return (null, null);
        }

        var note = await service.Notes.GetAsync(resource.Entity.NoteId);
        if (!note.IsValid || note.Entity == null)
        {
            result.AddErrorMessage(ServiceTexts.Note_TheNoteOfTheResourceDoes);
            return (null, null);
        }
        if (KntConst.IsSystemNoteType(note.Entity.NoteTypeDto?.Name))
        {
            result.AddErrorMessage(ServiceTexts.ResourceContent_TheResourcesOfKNoteSOwn);
            return (null, null);
        }

        return (resource.Entity, note.Entity);
    }
}
