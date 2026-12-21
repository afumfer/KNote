using KNote.Ai;
using KNote.ClientWin.Core;
using KNote.ClientWin.Core.Reports;
using KNote.ClientWin.Views;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Reports;
using KNote.Service.Core;
using KntScript;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.Text.Json;
using KNote.ClientWin.Resources;

namespace KNote.ClientWin.Controllers;

[KntAuthorize(EnumRoles.Guest)]
public class NoteEditorCtrl : CtrlNoteEditorEmbeddableBase<IViewNoteEditorEmbeddable<NoteExtendedDto>, NoteExtendedDto>
{
    #region Properties
       
    public bool EditMode { get; set; }

    // Consult mode: the user may read this note but not change it, i.e. lacks the role that saving a note
    // takes in its repository (the one KntNotesSaveExtendedAsyncCommand declares; a Guest). The Service
    // layer would refuse the save anyway: this only lets the editor say so up front, skip the autosave and
    // explain itself instead of showing a refusal when a change is about to be saved.
    public bool ConsultMode
        => Service != null && !Store.Security.IsAuthorized(typeof(KNote.Service.ServicesCommands.KntNotesSaveExtendedAsyncCommand), Service);

    public string ConsultModeMessage
        => string.Format(WinTexts.NoteEditor_YouCanReadThisNoteBut, Service?.RepositoryRef?.Name, Store.Security.GetRepositoryRoleName(Service));

    #endregion

    #region Constructor, Dispose, ...

    public NoteEditorCtrl(Store store) : base(store)
    {
        ControllerName = WinTexts.NoteEditor_NoteEditor;
        Store.Events.Subscribe<EntityDeleted<NoteExtendedDto>>(OnNoteDeletedElsewhere);
        Store.Events.Subscribe<EntitySaved<FolderDto>>(OnFolderSavedElsewhere);
        Store.Events.Subscribe<EntitySaved<RepositoryRef>>(OnRepositorySavedElsewhere);
        Store.Events.Subscribe<TraceNotesChanged>(OnTraceNotesChangedElsewhere);
    }

    // In OnFinalized, not Dispose: closing the editor goes through Finalize() only, so unsubscribing
    // in Dispose left every closed editor listening to Store.Events for the rest of the session
    // (Dispose also ends up here, through CtrlBase.Dispose -> Finalize).
    protected override Result<EControllerResult> OnFinalized()
    {
        Store.Events.Unsubscribe<EntityDeleted<NoteExtendedDto>>(OnNoteDeletedElsewhere);
        Store.Events.Unsubscribe<EntitySaved<FolderDto>>(OnFolderSavedElsewhere);
        Store.Events.Unsubscribe<EntitySaved<RepositoryRef>>(OnRepositorySavedElsewhere);
        Store.Events.Unsubscribe<TraceNotesChanged>(OnTraceNotesChangedElsewhere);
        return base.OnFinalized();
    }

    #endregion

    #region Store events

    private void OnNoteDeletedElsewhere(EntityDeleted<NoteExtendedDto> e)
    {
        if (EmbededMode)
            return;
        if (e.Entity.NoteId == Model.NoteId)
            Finalize();
    }

    // The renamed folder may be an ancestor of this note's own folder (the displayed path includes
    // every ancestor's name), so there's no cheap way to tell in advance whether it's actually
    // relevant - always recomputing the path is simple and cheap enough (one interactive rename at a
    // time, never a hot path).
    private async void OnFolderSavedElsewhere(EntitySaved<FolderDto> e)
    {
        if (Service == null)
            return;
        await View.RefreshFolderAndRepositoryDisplayAsync();
    }

    private async void OnRepositorySavedElsewhere(EntitySaved<RepositoryRef> e)
    {
        if (Service == null)
            return;
        await View.RefreshFolderAndRepositoryDisplayAsync();
    }

    // Only ADDS the relations this editor doesn't have yet (by TraceNoteId): the user's own pending,
    // unsaved changes to the trace lists (added/edited/removed items) and to the rest of the note are
    // kept as they are - TraceNotesChanged is only published for newly created relations.
    private async void OnTraceNotesChangedElsewhere(TraceNotesChanged e)
    {
        if (Service == null || !e.NoteIds.Contains(Model.NoteId))
            return;

        try
        {
            var from = await Service.Notes.GetTraceNotesFromAsync(Model.NoteId);
            var to = await Service.Notes.GetTraceNotesToAsync(Model.NoteId);

            var added = AddMissingTraceNotes(Model.TraceNotesFrom, from)
                | AddMissingTraceNotes(Model.TraceNotesTo, to);

            if (added)
                await View.RefreshTraceNotesDisplayAsync();
        }
        catch (Exception ex)
        {
            View.ShowInfo(ex.Message);
        }
    }

    private static bool AddMissingTraceNotes(List<TraceNoteDto> list, Result<List<TraceNoteDto>> fetched)
    {
        if (!fetched.IsValid || fetched.Entity == null)
            return false;

        var added = false;
        foreach (var traceNote in fetched.Entity)
        {
            if (list.Any(t => t.TraceNoteId == traceNote.TraceNoteId))
                continue;
            traceNote.SetIsDirty(false);  // already persisted: must not be saved again with the note
            list.Add(traceNote);
            added = true;
        }
        return added;
    }

    #endregion

    #region Controller specific events

    public event EventHandler<ControllerEventArgs<ServiceWithNoteId>> PostItEdit;
    protected virtual void OnPostItEdit()
    {
        var target = new ServiceWithNoteId { Service = Service, NoteId = Model.NoteId };
        PostItEdit?.Invoke(this, new ControllerEventArgs<ServiceWithNoteId>(target));
        Store.Events.Publish(new PostItEditRequested(target));
    }

    #endregion

    #region IViewEditorEmbeddable implementation

    protected override IViewNoteEditorEmbeddable<NoteExtendedDto> CreateView()
    {
        return Store.FactoryViews.Registry.Resolve<NoteEditorCtrl, IViewNoteEditorEmbeddable<NoteExtendedDto>>(this);
    }

    #endregion

    #region EditorBase controller override methods

    public override async Task<bool> LoadModelById(IKntService service, Guid noteId, bool refreshView = true)
    {
        try
        {                
            Service = service;

            // A note that can't be read (deleted in another window, say): its error, not a null reference.
            var result = await Service.Notes.GetExtendedAsync(noteId);
            if (!result.IsValid || result.Entity == null)
            {
                View.ShowInfo(string.IsNullOrEmpty(result.ErrorMessage) ? WinTexts.NoteEditor_TheNoteCouldNotBeRead : result.ErrorMessage);
                return false;
            }
            Model = result.Entity;
            Model.SetEmptyTextsForEditing();
            Model.SetIsDirty(false);
            if(refreshView)
                View.RefreshView();
            return true;
        }
        catch (Exception ex)
        {
            View.ShowInfo(ex.Message);
            return false;
        }
    }
        
    public override Task<bool> NewModel(IKntService service) => NewModelCoreAsync(service, refreshView: true);

    // A new note; with refreshView false, for who sets something more before drawing it (DiscardChangesAsync): two refreshes at
    // once (ModelToControls is async void) drew some lists twice.
    private async Task<bool> NewModelCoreAsync(IKntService service, bool refreshView)
    {
        try
        {
            Service = service;

            // Refused for a user who can't create notes in this repository (a Guest): said before any editor opens.
            var response = await Service.Notes.NewExtendedAsync();
            if (!response.IsValid)
            {
                ShowResultError(response);
                return false;
            }
            Model = response.Entity;

            // Evaluate whether to put the following default values in the service layer 
            // (null values are by default, we need empty strings so that the IsDirty is 
            //  not altered after leaving the view when there are no modifications).
            Model.Topic = WinTexts.NoteEditor_NewTopic;                
            Model.Tags = "";
            Model.Description = "";            

            // Context default values
            if((Store.ActiveFolderWithServiceRef?.FolderInfo != null) 
                && (Store.ActiveFolderWithServiceRef.ServiceRef.IdServiceRef == Service.IdServiceRef) )
            {
                Model.FolderId = Store.ActiveFolderWithServiceRef.FolderInfo.FolderId;
                Model.FolderDto = Store.ActiveFolderWithServiceRef.FolderInfo.GetSimpleDto<FolderDto>();
            }
            else
            {                
                var folder = (await Service.Folders.GetAsync(KntConst.DefaultFolderNumber)).Entity;
                Model.FolderId = folder.FolderId;
                Model.FolderDto = folder;
            }

            Model.SetIsDirty(false);

            if (refreshView)
                View.RefreshView();

            return true;
        }
        catch (Exception ex)
        {
            View.ShowInfo(ex.Message);
        }
        return false;
    }

    public static string DiscardChangesQuestion => WinTexts.NoteEditor_DiscardTheChangesNotSavedYet;
    public static string DiscardNewNoteQuestion => WinTexts.NoteEditor_DiscardTheChangesOfThisNew;

    /// <summary>
    /// «Undo»: after confirming, everything not saved yet is discarded (its text and data, and the resources, tasks, alarms,
    /// relations, attributes, type and folder changed in the editor, which only go to the database with the note): a note that
    /// exists is read again from the database; a new one goes back to blank, in its folder. Nothing changes in the database.
    /// True if the changes were discarded.
    /// </summary>
    public async Task<bool> DiscardChangesAsync()
    {
        if (Service == null || Model == null)
            return false;

        var isNew = Model.NoteId == Guid.Empty;
        if (View.ShowInfo(isNew ? DiscardNewNoteQuestion : DiscardChangesQuestion, WinTexts.NoteEditor_DiscardChanges, MessageBoxButtons.YesNo) != DialogResult.Yes)
            return false;

        if (!isNew)
            return await LoadModelById(Service, Model.NoteId);

        var folderId = Model.FolderId;
        var folder = Model.FolderDto;
        if (!await NewModelCoreAsync(Service, refreshView: false))
            return false;
        if (folder != null)
        {
            Model.FolderId = folderId;
            Model.FolderDto = folder;
            Model.SetIsDirty(false);
        }
        View.RefreshView();
        return true;
    }

    protected override Result<EControllerResult> OnInitialized()
    {
        var result = base.OnInitialized();

        // Opened in its own window (not the read-only one embedded in KNoteManagement) by a user who can't
        // change it: said up front, before the user starts typing.
        if (result.IsValid && !EmbededMode && ConsultMode)
            View.ShowInfo(ConsultModeMessage);

        return result;
    }

    protected override async Task<bool> SaveModelCore()
    {
        View.RefreshModel();

        if (!Model.IsDirty())
            return true;

        if (ConsultMode)
        {
            View.ShowInfo(string.Format(WinTexts.NoteEditor_TheChangesCanTBeSaved, ConsultModeMessage));
            return false;
        }

        var isNew = (Model.NoteId == Guid.Empty);
                        
        var msgVal = Model.GetErrorMessage();
        if (!string.IsNullOrEmpty(msgVal))
        {
            View.ShowInfo(msgVal);
            return false;
        }

        try
        {                                
            var response = await Service.Notes.SaveExtendedAsync(Model);

            if (response.IsValid)
            {
                Model = response.Entity;
                    
                Model.SetIsDirty(false);
                Model.SetIsNew(false);

                if (!isNew)
                    OnSavedEntity(response.Entity);
                else
                    OnAddedEntity(response.Entity);

                // Experimental
                //View.RefreshView();
                View.RefreshViewOnlyRequiredCtrl();

                // TODO: future version ... notify actions.
                // NotifyMessage($"Note {Model?.NoteNumber.ToString()} saved");
            }
            else
            {
                View.ShowInfo(response.ErrorMessage);
                return false;
            }
        }
        catch (Exception ex)
        {
            View.ShowInfo(ex.Message);
            return false;
        }

        return true;
    }

    public override async Task<bool> DeleteModel()
    {
        return await DeleteModel(Service, Model.NoteId);
    }

    public override async Task<bool> DeleteModel(IKntService service, Guid noteId)
    {
        // A note that has not been persisted yet (NoteId == Guid.Empty) has nothing to delete
        // in the database. If the user has not changed anything either, just close the editor
        // without asking or showing any message.
        var isNew = (noteId == Guid.Empty);
        if (isNew && !Model.IsDirty())
            return true;

        var result = View.ShowInfo(WinTexts.NoteEditor_AreYouSureYouWantTo, WinTexts.KNoteManagementForm_ToolDeleteNote_ToolTipText, MessageBoxButtons.YesNo);
        if (result == DialogResult.Yes || result == DialogResult.Yes)
        {
            if (isNew)
                return true;

            try
            {
                var response = await service.Notes.DeleteExtendedAsync(noteId);

                if (response.IsValid)
                {
                    OnDeletedEntity(response.Entity);
                    return true;
                }
                else
                    View.ShowInfo(response.ErrorMessage);
            }
            catch (Exception ex)
            {
                View.ShowInfo(ex.Message);
            }
        }
        return false;
    }

    #endregion

    #region Controller specific methods

    public NoteKAttributeDto EditAttribute(NoteKAttributeDto noteAttribute)
    {
        var noteAttributeEditor = new NoteAttributeEditorCtrl(Store);

        noteAttributeEditor.AutoDBSave = false;  // don't save automatically
            
        noteAttributeEditor.LoadModel(Service, noteAttribute, false);

        var res = noteAttributeEditor.RunModal();
        if (res.Entity == EControllerResult.Executed)
        {
            return noteAttributeEditor.Model;
        }
        else
        {
            // RunModal catches what fails while the editor is prepared: without this, a double click did nothing.
            if (res.Entity == EControllerResult.Error)
                View.ShowInfo(res.ErrorMessage);
            return null;
        }
    }

    public async Task<bool> RequestChangeNoteType(Guid? oldSelectedId)
    {
        var noteTypesSelector = new NoteTypesSelectorCtrl(Store);
        var resCanLoadEntities = await noteTypesSelector.LoadEntities(Service, false);            
        if (resCanLoadEntities)
        {
            var res = noteTypesSelector.RunModal();
            if (res.Entity == EControllerResult.Executed)
            {
                if (oldSelectedId == noteTypesSelector.SelectedEntity.NoteTypeId)
                    return false;
                else                    
                    return await AplyChangeNoteType(noteTypesSelector.SelectedEntity);                    
            }                                    
        }
        else
            View.ShowInfo(WinTexts.NoteEditor_CannotLoadTheListOfNote);

        return false ;
    }

    public async Task<bool> AplyChangeNoteType(NoteTypeDto newType)
    {
        try
        {
            Model.NoteTypeId = newType?.NoteTypeId;
            Model.NoteTypeDto = newType;

            // Delete old attributes 
            Model.KAttributesDto.RemoveAll(_ => _.KAttributeNoteTypeId != null);

            if (newType == null)
                return true;

            // Add new attributes
            Model.KAttributesDto = await Service.Notes.UtilCompleteNoteAttributesAsync(Model.KAttributesDto, Model.NoteId, newType.NoteTypeId);                
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public async Task<KMessageDto> NewMessage()
    {
        var messageEditor = new MessageEditorCtrl(Store);

        messageEditor.AutoDBSave = false;  // don't save automatically
            
        await messageEditor.NewModel(Service);            
        messageEditor.Model.NoteId = Model.NoteId;
        messageEditor.Model.Comment = WinTexts.NoteEditor_AditionalTextForMessage;
        var userDto = (await Service.Users.GetByUserNameAsync(Store.AppUserName)).Entity;
        messageEditor.Model.UserId = userDto.UserId;
        messageEditor.Model.UserFullName = userDto.FullName;
        messageEditor.Model.AlarmActivated = true;
        messageEditor.Model.AlarmDateTime = DateTime.Now;
        messageEditor.Model.SetIsNew(true);

        var res = messageEditor.RunModal();

        if(res.Entity == EControllerResult.Executed)
        {                
            Model.Messages.Add(messageEditor.Model);
            return messageEditor.Model;
        }            
        else
            // TODO: show error here 
            return null;            
    }

    public KMessageDto EditMessage(Guid messageId)
    {
        var messageEditor = new MessageEditorCtrl(Store);

        messageEditor.AutoDBSave = false;  // don't save automatically
            
        var message = Model.Messages.Where(_ => _.KMessageId == messageId).SingleOrDefault();            
        messageEditor.LoadModel(Service, message, false);

        var res = messageEditor.RunModal();
        if (res.Entity == EControllerResult.Executed)
        {                
            return messageEditor.Model;
        }
        else
            return null;
    }

    public bool DeleteMessage(Guid messageId)
    {
        bool res = false;

        KMessageDto msgDel = null;
        foreach (var item in Model.Messages)
        {
            if (item.KMessageId == messageId)
            {
                msgDel = item;
                break;
            }
        }

        if (msgDel != null)
        {
            if (msgDel.IsNew())
                Model.Messages.Remove(msgDel);
            else
                msgDel.SetIsDeleted(true);
            res = true;
        }

        return res;
    }

    public async Task<NoteTaskDto> NewTask(string defaultDescription = "", int countTasks = 0)
    {
        var taskEditor = new TaskEditorCtrl(Store);

        taskEditor.AutoDBSave = false;  // don't save automatically

        await taskEditor.NewModel(Service);
        taskEditor.Model.NoteId = Model.NoteId;            
        var userDto = (await Service.Users.GetByUserNameAsync(Store.AppUserName)).Entity;
        taskEditor.Model.UserId = userDto.UserId;
        taskEditor.Model.UserFullName = userDto.FullName;
        taskEditor.Model.Description = defaultDescription ?? "";
        taskEditor.Model.Priority = countTasks + 1;
        taskEditor.Model.StartDate = DateTime.Now;
        taskEditor.Model.SetIsNew(true);

        var res = taskEditor.RunModal();
        if (res.Entity == EControllerResult.Executed)
        {
            Model.Tasks.Add(taskEditor.Model);
            return taskEditor.Model;
        }
        else                            
            return null;
            
    }

    public NoteTaskDto EditTask(Guid taskId)
    {
        var taskEditor = new TaskEditorCtrl(Store);

        taskEditor.AutoDBSave = false;  // don't save automatically            

        var task = Model.Tasks.Where(_ => _.NoteTaskId == taskId).SingleOrDefault();            
        taskEditor.LoadModel(Service, task, false);

        var res = taskEditor.RunModal();
        if (res.Entity == EControllerResult.Executed)
        {
            return taskEditor.Model;
        }
        else
            return null;
    }

    public bool DeleteTask(Guid taskId)
    {
        bool res = false;

        NoteTaskDto tskDel = null;
        foreach (var item in Model.Tasks)
        {
            if (item.NoteTaskId == taskId)
            {
                tskDel = item;
                break;
            }
        }

        if (tskDel != null)
        {
            if (tskDel.IsNew())
                Model.Tasks.Remove(tskDel);
            else
                tskDel.SetIsDeleted(true);
            res = true;
        }

        return res;
    }

    // ownerIsFromSide = true: this note is the FromId side (an outgoing relation), staged into
    // Model.TraceNotesTo - matches the "Trace node to:" list. False: this note is the ToId side
    // (an incoming relation), staged into Model.TraceNotesFrom - the "Trace node from:" list.
    // See KntNotesSaveExtendedAsyncCommand's matching comments for the same convention.
    // relatedNoteId: the other note already chosen (a similar note related from the Trace notes tab).
    public async Task<TraceNoteDto> NewTraceNote(bool ownerIsFromSide, Guid? relatedNoteId = null)
    {
        var traceEditor = new TraceNoteEditorCtrl(Store);

        traceEditor.AutoDBSave = false;  // don't save automatically

        await traceEditor.NewModel(Service);
        traceEditor.OwnerIsFromSide = ownerIsFromSide;
        if (ownerIsFromSide)
            traceEditor.Model.FromId = Model.NoteId;
        else
            traceEditor.Model.ToId = Model.NoteId;
        traceEditor.Model.SetIsNew(true);
        await traceEditor.LoadTraceNoteTypeOptionsAsync();
        if (relatedNoteId != null)
            await traceEditor.SetRelatedNoteAsync(relatedNoteId.Value);

        var res = traceEditor.RunModal();
        if (res.Entity == EControllerResult.Executed)
        {
            if (ownerIsFromSide)
                Model.TraceNotesTo.Add(traceEditor.Model);
            else
                Model.TraceNotesFrom.Add(traceEditor.Model);
            return traceEditor.Model;
        }
        else
            return null;
    }

    public async Task<TraceNoteDto> EditTraceNote(Guid traceNoteId, bool ownerIsFromSide)
    {
        var traceEditor = new TraceNoteEditorCtrl(Store);

        traceEditor.AutoDBSave = false;  // don't save automatically

        var list = ownerIsFromSide ? Model.TraceNotesTo : Model.TraceNotesFrom;
        var traceNote = list.Where(_ => _.TraceNoteId == traceNoteId).SingleOrDefault();
        if (traceNote == null)
            return null;

        traceEditor.OwnerIsFromSide = ownerIsFromSide;
        traceEditor.LoadModel(Service, traceNote, false);
        await traceEditor.LoadRelatedNoteInfoAsync();
        await traceEditor.LoadTraceNoteTypeOptionsAsync();

        var res = traceEditor.RunModal();
        if (res.Entity == EControllerResult.Executed)
            return traceEditor.Model;
        else
            return null;
    }

    // Opens the OTHER note of the relation (the one shown in the "Trace notes" row) in its own
    // note editor window - same "edit existing note" path as KNoteManagementCtrl.EditNote.
    public async Task<bool> EditRelatedNote(Guid traceNoteId, bool ownerIsFromSide)
    {
        var list = ownerIsFromSide ? Model.TraceNotesTo : Model.TraceNotesFrom;
        var traceNote = list.SingleOrDefault(_ => _.TraceNoteId == traceNoteId);
        if (traceNote == null)
            return false;

        return await OpenNoteAsync(ownerIsFromSide ? traceNote.ToId : traceNote.FromId);
    }

    // Another note of this repository in its own note editor window.
    public async Task<bool> OpenNoteAsync(Guid noteId)
    {
        var noteEditorCtrl = new NoteEditorCtrl(Store);
        if (!await noteEditorCtrl.LoadModelById(Service, noteId, false))
        {
            noteEditorCtrl.Finalize();
            return false;
        }

        noteEditorCtrl.Run();
        return true;
    }

    /// <summary>
    /// No note, or one not saved yet. As the rest of the editor, by NoteId == Guid.Empty: a new note (NewExtendedAsync) doesn't come with
    /// IsNew() set, and asking for its suggestions or its history gave «The note is required».
    /// </summary>
    private bool IsUnsavedNote => Model == null || Model.NoteId == Guid.Empty || Model.IsNew();

    /// <summary>
    /// KNote Atlas, stage 3b (B9, B10): the group «Suggested by KNote» of the Trace notes tab (IKntRelationsService.GetSuggestedAsync):
    /// what the job keeps or, in a note pending and with the job off, what is calculated at the moment. The relations added in this editor
    /// and not saved yet leave their notes out too. Null when there is nothing to ask: a new note.
    /// </summary>
    public async Task<Result<NoteSuggestionsDto>> GetSuggestedRelationsAsync()
    {
        if (Service == null || IsUnsavedNote)
            return null;

        var result = await Service.Relations.GetSuggestedAsync(Model.NoteId);
        if (result.IsValid && result.Entity != null)
        {
            var related = Model.TraceNotesFrom.Concat(Model.TraceNotesTo)
                .Where(t => !t.IsDeleted())
                .Select(t => t.FromId == Model.NoteId ? t.ToId : t.FromId)
                .ToHashSet();
            result.Entity.Relations = result.Entity.Relations.Where(r => !related.Contains(r.NoteId)).ToList();
        }
        return result;
    }

    /// <summary>The group «Suggested by KNote» was left folded: remembered in KNoteState.config when the app saves it.</summary>
    public bool SuggestedRelationsCollapsed
    {
        get => Store.State.Session.SuggestedRelationsCollapsed;
        set => Store.State.Session.SuggestedRelationsCollapsed = value;
    }

    /// <summary>
    /// KNote Atlas, stage 3b (B11): a suggestion made a relation of the person, in the editor of relations with the other note fixed (its
    /// type, order and weight chosen there) and saved at once, on the pair of notes (IKntRelationsService.ConfirmAsync): from the note that
    /// cites to the cited one, a similar one from this note. It is added to the relations of the editor as saved (its changes not saved
    /// yet are kept). Null if cancelled or refused.
    /// </summary>
    public async Task<TraceNoteDto> ConfirmSuggestionAsync(SuggestedRelationDto line)
    {
        if (Service == null || IsUnsavedNote || line == null)
            return null;

        var outgoing = RelationSuggestionRules.ConfirmOutgoing(line);
        var noteId = Model.NoteId;
        var traceEditor = new TraceNoteEditorCtrl(Store) { AutoDBSave = false, Caption = WinTexts.NoteEditor_ConfirmASuggestionOfKNote };
        await traceEditor.NewModel(Service);
        traceEditor.OwnerIsFromSide = outgoing;
        if (outgoing)
            traceEditor.Model.FromId = noteId;
        else
            traceEditor.Model.ToId = noteId;
        traceEditor.Model.Weight = 1;
        traceEditor.Model.SetIsNew(true);
        await traceEditor.LoadTraceNoteTypeOptionsAsync();
        await traceEditor.SetRelatedNoteAsync(line.NoteId);

        TraceNoteDto confirmed = null;
        traceEditor.SaveAction = async traceNote =>
        {
            var result = await Service.Relations.ConfirmAsync(new RelationConfirmDto
            {
                NoteId = noteId,
                OtherNoteId = line.NoteId,
                Outgoing = outgoing,
                TraceNoteTypeId = traceNote.TraceNoteTypeId,
                Order = traceNote.Order,
                Weight = traceNote.Weight,
                Mentions = line.Cites || line.CitedBy,
                Similarity = line.Similarity
            });
            confirmed = result.IsValid ? result.Entity : null;
            return result;
        };

        var res = traceEditor.RunModal();
        if (res.Entity != EControllerResult.Executed || confirmed == null || Model?.NoteId != noteId)
            return null;
        confirmed.SetIsNew(false);
        confirmed.SetIsDirty(false);
        (outgoing ? Model.TraceNotesTo : Model.TraceNotesFrom).Add(confirmed);
        return confirmed;
    }

    /// <summary>
    /// KNote Atlas, stage 3b (B12): the pair dismissed at once (IKntRelationsService.DismissAsync), without asking: it is undone relating
    /// the notes by hand. False if refused (the reason, shown).
    /// </summary>
    public async Task<bool> DismissSuggestionAsync(SuggestedRelationDto line)
    {
        if (Service == null || IsUnsavedNote || line == null)
            return false;
        try
        {
            var result = await Service.Relations.DismissAsync(new RelationPairDto { NoteId = Model.NoteId, OtherNoteId = line.NoteId });
            if (result.IsValid)
                return true;
            ShowResultError(result);
            return false;
        }
        catch (Exception ex)
        {
            View.ShowInfo(ex.Message);
            return false;
        }
    }

    /// <summary>
    /// The history of the note (H.3), a page of its rows, the newest first (H20: 100 at a time, from skip). Null for a new note
    /// (it has none yet).
    /// </summary>
    public async Task<Result<NoteHistoryPageDto>> GetHistoryAsync(int skip = 0)
    {
        if (Service == null || IsUnsavedNote)
            return null;
        return await Service.History.GetNoteHistoryAsync(Model.NoteId, skip);
    }

    /// <summary>
    /// KNote Atlas, stage 3b (B15): the graph of the note, as saved, in a window of its own (NoteGraphCtrl), whose notes open in their
    /// editor. A note not saved yet has none.
    /// </summary>
    public async Task<bool> ShowGraphAsync()
    {
        if (Service == null || IsUnsavedNote)
        {
            View.ShowInfo(WinTexts.NoteEditor_SaveTheNoteFirst);
            return false;
        }

        // Not through this editor: the graph stays open after it is closed.
        var store = Store;
        var service = Service;
        var graphCtrl = new NoteGraphCtrl(store, service, Model.NoteId, HistoryNoteTitle, async noteId =>
        {
            var noteEditorCtrl = new NoteEditorCtrl(store);
            if (!await noteEditorCtrl.LoadModelById(service, noteId, false))
            {
                noteEditorCtrl.Finalize();
                return false;
            }
            noteEditorCtrl.Run();
            return true;
        });
        if (!await graphCtrl.LoadAsync())
        {
            View.ShowInfo(graphCtrl.Error);
            graphCtrl.Finalize();
            return false;
        }
        graphCtrl.Run();
        return true;
    }

    /// <summary>«See this version» (H18): the note as it was after that change, in a window of its own (NoteVersionCtrl).</summary>
    public async Task ShowVersionAsync(KLogDto row, bool canRestore = false)
    {
        if (row == null || Service == null || Model == null)
            return;
        var versionCtrl = new NoteVersionCtrl(Store, Service, Model.NoteId, row, HistoryNoteTitle,
            canRestore && CanRestoreVersions ? () => RestoreVersionAsync(row) : null);
        if (await versionCtrl.LoadAsync())
            versionCtrl.Run();
        else
        {
            View.ShowInfo(versionCtrl.Error);
            versionCtrl.Finalize();
        }
    }

    /// <summary>«Compare» (H22): what that change did, or that version against the note now, in a window of its own (NoteCompareCtrl).</summary>
    public async Task CompareAsync(KLogDto row)
    {
        if (row == null || Service == null || Model == null || !HistoryRules.CanCompare(row))
            return;
        var compareCtrl = new NoteCompareCtrl(Store, Service, Model.NoteId, row, HistoryNoteTitle);
        if (await compareCtrl.LoadAsync(withCurrentNote: false))
            compareCtrl.Run();
        else
        {
            View.ShowInfo(compareCtrl.Error);
            compareCtrl.Finalize();
        }
    }

    /// <summary>The editor can restore versions: in its own window (not the read-only one embedded in the main window).</summary>
    public bool CanRestoreVersions => EditMode && !ConsultMode;

    /// <summary>
    /// «Restore» (H23): after confirming, the changes not saved are saved first (if they can't be, nothing is restored); then the
    /// version is restored and the note read again. What couldn't be restored is told. True if the note changed.
    /// </summary>
    public async Task<bool> RestoreVersionAsync(KLogDto row)
    {
        if (row == null || Service == null || IsUnsavedNote)
            return false;
        if (!CanRestoreVersions)
        {
            View.ShowInfo(ConsultMode ? string.Format(WinTexts.NoteEditor_TheNoteCanTBeRestored, ConsultModeMessage) : WinTexts.NoteEditor_OpenTheNoteInItsEditor);
            return false;
        }

        View.RefreshModel();
        var who = string.IsNullOrEmpty(row.UserName) ? "" : string.Format(WinTexts.NoteCompare_By, row.UserName);
        var question = string.Format(WinTexts.NoteEditor_RestoreTheNoteAsItWas, HistoryRules.WhenText(row), who)
            + (Model.IsDirty() ? WinTexts.NoteEditor_YourUnsavedChangesAreSavedFirst : "")
            + WinTexts.NoteEditor_TheNoteAsItIsNow;
        if (View.ShowInfo(question, WinTexts.NoteEditor_RestoreThisVersion, MessageBoxButtons.YesNo) != DialogResult.Yes)
            return false;

        if (Model.IsDirty() && !await SaveModel())
            return false;

        try
        {
            var result = await Service.History.RestoreNoteVersionAsync(Model.NoteId, row.KLogId);
            if (!result.IsValid)
            {
                View.ShowInfo(result.ErrorMessage);
                return false;
            }
            if (result.Entity.Changed && await LoadModelById(Service, Model.NoteId))
                OnSavedEntity(Model);
            if (result.Entity.Notices.Count > 0)
                View.ShowInfo(string.Join(Environment.NewLine, result.Entity.Notices));
            return result.Entity.Changed;
        }
        catch (Exception ex)
        {
            View.ShowInfo(ex.Message);
            return false;
        }
    }

    private string HistoryNoteTitle => $"#{Model.NoteNumber} · {Model.Topic}";

    public bool DeleteTraceNote(Guid traceNoteId, bool ownerIsFromSide)
    {
        bool res = false;

        var list = ownerIsFromSide ? Model.TraceNotesTo : Model.TraceNotesFrom;

        TraceNoteDto tnDel = null;
        foreach (var item in list)
        {
            if (item.TraceNoteId == traceNoteId)
            {
                tnDel = item;
                break;
            }
        }

        if (tnDel != null)
        {
            if (tnDel.IsNew())
                list.Remove(tnDel);
            else
                tnDel.SetIsDeleted(true);
            res = true;
        }

        return res;
    }

    public async Task<ResourceDto> NewResource()
    {
        var resource = new ResourceEditorCtrl(Store);
        resource.AutoDBSave = false;  // don't save automatically

        await resource.NewModel(Service);
        resource.Model.NoteId = Model.NoteId;
        resource.Model.SetIsNew(true);
            
        var res = resource.RunModal();

        if (res.Entity == EControllerResult.Executed)
        {
            Model.Resources.Add(resource.Model);
            return resource.Model;
        }
        else if (res.Entity == EControllerResult.Error)
        {
            View.ShowInfo(string.Format(WinTexts.NoteEditor_Error, res.ErrorMessage));
            return null;
        }
        else
            return null;            
    }

    public ResourceDto NewResourceFromClipboard(bool contentInDB = false)
    {
        try
        {
            if (!Clipboard.ContainsImage())
            {
                View.ShowInfo(WinTexts.NoteEditor_YouDoNotHaveAnyImages, KntConst.AppName);
                return null;
            }
            
            var newResource = new ResourceDto();
            newResource.SetIsNew(true);
            newResource.ResourceId = Guid.NewGuid();
            newResource.NoteId = Model.NoteId;
            newResource.ContentInDB = contentInDB;
            newResource.Description = KntConst.ClipboardImageResourceDescription;
            newResource.Order = 0;
            newResource.Name = "ClipboardImg_" + newResource.ResourceId.ToString() + ".png";
            newResource.FileType = Store.KntTextUtils.ExtensionFileToFileType(".png");
            newResource.Container = Service.Notes.UtilGetDefaultNewResourceContainer();

            // Get image from clipboard and convert to byte array
            using (Image img = Clipboard.GetImage())
            {
                if (img != null)
                {
                    using (var ms = new MemoryStream())
                    {                    
                        img.Save(ms, ImageFormat.Png);
                        newResource.ContentArrayBytes = ms.ToArray();
                    }
                }                    
            }

            Service.Notes.UtilManageResourceContent(newResource);

            Model.Resources.Add(newResource);
            return newResource;
        }
        catch (Exception ex)
        {
            View.ShowInfo(string.Format(WinTexts.NoteEditor_Error, ex.Message));
            return null;
        }

    }

    public ResourceDto NewResourceFromFile(string filePath, bool contentInDB = false)
    {
        try
        {
            if (!File.Exists(filePath))
            {
                View.ShowInfo(string.Format(WinTexts.NoteEditor_TheFileDoesNotExist, filePath), KntConst.AppName);
                return null;
            }

            var fileName = Service.ReplaceSpecialCharacters(Path.GetFileName(filePath));

            // KNote Atlas, stage 4 (D6): the same limit as the Web.
            if (ResourceFileRules.SizeError(Path.GetFileName(filePath), new FileInfo(filePath).Length) is string sizeError)
            {
                View.ShowInfo(sizeError, KntConst.AppName);
                return null;
            }

            var newResource = new ResourceDto();
            newResource.SetIsNew(true);
            newResource.ResourceId = Guid.NewGuid();
            newResource.NoteId = Model.NoteId;
            newResource.ContentInDB = contentInDB;
            newResource.Description = fileName;
            newResource.Order = 0;
            newResource.Name = newResource.ResourceId.ToString() + "_" + fileName;
            newResource.FileType = Store.KntTextUtils.ExtensionFileToFileType(Path.GetExtension(filePath));
            newResource.Container = Service.Notes.UtilGetDefaultNewResourceContainer();
            newResource.ContentArrayBytes = File.ReadAllBytes(filePath);

            Service.Notes.UtilManageResourceContent(newResource);

            Model.Resources.Add(newResource);
            return newResource;
        }
        catch (Exception ex)
        {
            View.ShowInfo(string.Format(WinTexts.NoteEditor_Error, ex.Message));
            return null;
        }
    }

    public Task<ResourceDto> EditResource(Guid resourceId)
    {
        var resourceEditor = new ResourceEditorCtrl(Store);
        resourceEditor.AutoDBSave = false;  // don't save automatically

        var resource = Model.Resources.Where(_ => _.ResourceId == resourceId).SingleOrDefault();                     

        resourceEditor.LoadModel(Service, resource, false);
        
        var res = resourceEditor.RunModal();
        if (res.Entity == EControllerResult.Executed)
        {
            return Task.FromResult(resourceEditor.Model);
        }
        else
            return Task.FromResult<ResourceDto>(null);
    }

    #region Describe photos (KNote Atlas, stage 4)

    /// <summary>
    /// «Summarize document» or «Translate document» (KNote Atlas, stage 2) for a document of this note already saved: its window, not
    /// modal. transcribe: what «Transcribe them first» does (the window with the transcription of the document).
    /// </summary>
    public async Task ShowLongDocumentSummaryAsync(ResourceDto document, Action transcribe, EnumDocumentProcessKind kind = EnumDocumentProcessKind.Summarize)
    {
        var summary = new LongDocumentSummaryCtrl(Store);
        await summary.LoadAsync(Store.GetServiceRef(Service.IdServiceRef), document, kind);
        if (transcribe != null)
            summary.TranscribeRequested += (_, _) => transcribe();
        summary.Run();
    }

    // The model that describes the photos (Store.GetPhotoDescriberAsync).
    public Task<(AiProviderRef Provider, ResourceDescriberDto Info)> GetPhotoDescriberAsync() => Store.GetPhotoDescriberAsync(Service);

    // Only the photos and the documents (4.4c) already saved and without changes of this editor: the AI writes in the repository.
    public static bool CanDescribeNow(ResourceDto resource) =>
        (AiPhotoRules.CanDescribe(resource) || AiDocumentRules.CanSummarize(resource)) && !resource.IsNew() && !resource.IsDirty();

    // Locks the descriptions people wrote (the choice «Keep them and lock them»), as the resource editor saves.
    public async Task<List<string>> LockDescriptionsAsync(IEnumerable<ResourceDto> resources)
    {
        var errors = new List<string>();
        foreach (var resource in resources)
        {
            resource.DescriptionByUser = true;
            var saved = await Service.Notes.SaveResourceAsync(resource);
            if (saved.IsValid)
                resource.SetIsDirty(false);
            else
                errors.Add($"{resource.GetTitle()}: {saved.ErrorMessage}");
        }
        return errors;
    }

    // Describes the photos and summarizes the documents (4.4c) one after another (progress: "2 of 5"); cancelling stops after the
    // one being done. Each one done is updated in this editor, without making it dirty: saving the note keeps it
    // (ResourceInfoDto.LoadedDescription).
    public async Task<(int Described, List<string> Errors)> DescribePhotosAsync(AiProviderRef provider, IReadOnlyList<ResourceDto> photos,
        IProgress<string> progress, CancellationToken cancellationToken)
    {
        var chatClient = ChatClientFactory(provider);
        var described = 0;
        var errors = new List<string>();
        for (var i = 0; i < photos.Count && !cancellationToken.IsCancellationRequested; i++)
        {
            var photo = photos[i];
            var isPhoto = AiPhotoRules.IsPhoto(photo);
            progress?.Report(photos.Count > 1 ? string.Format(WinTexts.NoteEditor_DescribingOf, i + 1, photos.Count)
                : isPhoto ? WinTexts.NoteEditor_DescribingThePhoto : WinTexts.NoteEditor_WritingTheShortSummaryOfThe);
            try
            {
                var res = isPhoto
                    ? await AiPhotoDescriber.DescribeAsync(Service, chatClient, provider, photo.ResourceId, replacePersonDescription: true,
                        Store.Logger, cancellationToken)
                    : await AiDocumentSummarizer.SummarizeAsync(Service, chatClient, provider, photo.ResourceId, replacePersonDescription: true,
                        Store.Logger, cancellationToken);
                if (!res.IsValid)
                {
                    errors.Add($"{photo.GetTitle()}: {res.ErrorMessage}");
                    continue;
                }

                photo.Description = res.Entity.Description;
                photo.DescriptionModel = res.Entity.DescriptionModel;
                photo.DescriptionByUser = res.Entity.DescriptionByUser;
                photo.LoadedDescription = res.Entity.Description;
                photo.SetIsDirty(false);
                described++;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                errors.Add($"{photo.GetTitle()}: {ex.Message}");
            }
        }
        return (described, errors);
    }

    #endregion

    #region The text of the documents (KNote Atlas, stage 4, 4.4b)

    // A document already saved and without changes of this editor: its text is the one of the repository.
    public static bool CanReadNow(ResourceDto resource) =>
        resource != null && DocumentTextRules.IsDocument(resource) && !resource.IsNew() && !resource.IsDirty();

    // Its whole text (ClientWin shows it all; the Web, its beginning).
    public Task<Result<ResourceTextDto>> GetDocumentTextAsync(ResourceDto resource) =>
        Service.ResourceContent.GetDocumentTextAsync(resource.ResourceId);

    // Reads it and keeps its text (also when it was read: the reader may read it better now). Staff (the command checks it).
    public Task<Result<DocumentReadDto>> ReadDocumentAsync(ResourceDto resource) =>
        Service.ResourceContent.ReadDocumentAsync(resource.ResourceId);

    #endregion

    #region The scanned pages of a document (KNote Atlas, stage 4, 4.5b)

    // The client of the model (the tests give their own).
    internal Func<AiProviderRef, Microsoft.Extensions.AI.IChatClient> ChatClientFactory { get; set; } = provider => AiChatClientFactory.Create(provider);

    // Its scanned pages pending of a transcription (Entity null: none).
    public async Task<Result<ScannedDocumentDto>> GetScannedPagesAsync(ResourceDto resource)
    {
        var scanned = await Service.ResourceContent.GetScannedDocumentsAsync(resource.ResourceId);
        var result = new Result<ScannedDocumentDto> { Entity = scanned.Entity?.FirstOrDefault() };
        result.AddErrors(scanned);
        return result;
    }

    // The pace of the last run of «Process pending resources» of the repository, for the estimate (null: none yet).
    public async Task<double?> GetSecondsPerPageAsync()
    {
        var status = await Service.ResourceContent.GetProcessingStatusAsync();
        return status.IsValid ? status.Entity?.SecondsPerPage : null;
    }

    // Transcribes these pages one after another (progress: the pages done and the text); canceling stops at once (the page being
    // done is not kept). A document whose summary waited for its pages (AiDocumentRules.WaitsForSummary) is summarized at the
    // end, as decided by the owner, and updated in this editor without making it dirty.
    public async Task<(int Transcribed, List<string> Errors, bool Summarized)> TranscribePagesAsync(AiProviderRef provider, ResourceDto document,
        IReadOnlyList<int> pages, IProgress<(int Done, string Text)> progress, CancellationToken cancellationToken)
    {
        var chatClient = ChatClientFactory(provider);
        var transcribed = 0;
        var errors = new List<string>();
        for (var i = 0; i < pages.Count && !cancellationToken.IsCancellationRequested; i++)
        {
            progress?.Report((i, DocumentTexts.TranscriptionProgress(i, pages.Count)));
            try
            {
                var res = await AiPageTranscriber.TranscribeAsync(Service, chatClient, provider, document.ResourceId, pages[i], Store.Logger, cancellationToken);
                if (res.IsValid)
                    transcribed++;
                else if (!res.HasError(KntErrorCodes.NotPendingTranscription))
                {
                    errors.Add($"{DocumentTexts.PageHeading(pages[i])}: {res.ErrorMessage}");
                    if (res.HasError(KntErrorCodes.FileNotAvailable))
                        break;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                errors.Add($"{DocumentTexts.PageHeading(pages[i])}: {ex.Message}");
            }
        }

        var summarized = false;
        if (!cancellationToken.IsCancellationRequested && transcribed > 0 && AiDocumentRules.WaitsForSummary(document))
        {
            progress?.Report((pages.Count, WinTexts.NoteEditor_WritingTheShortSummaryOfThe));
            try
            {
                var res = await AiDocumentSummarizer.SummarizeAsync(Service, chatClient, provider, document.ResourceId,
                    replacePersonDescription: false, Store.Logger, cancellationToken);
                if (res.IsValid)
                {
                    document.Description = res.Entity.Description;
                    document.DescriptionModel = res.Entity.DescriptionModel;
                    document.DescriptionByUser = res.Entity.DescriptionByUser;
                    document.LoadedDescription = res.Entity.Description;
                    document.SetIsDirty(false);
                    summarized = true;
                }
                else
                    errors.Add(res.ErrorMessage);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                errors.Add(ex.Message);
            }
        }
        return (transcribed, errors, summarized);
    }

    // Where a page of the PDF is shown («See the original page»): its file here or, without it, its URL; at the page with #page=N,
    // which the PDF viewer of WebView2 follows.
    public string OriginalPageUrl(ResourceDto document, int page)
    {
        var path = Service.Notes.UtilGetResourceFilePath(document);
        var url = !string.IsNullOrEmpty(path) && File.Exists(path) ? new Uri(path).AbsoluteUri : document.FullUrl;
        return string.IsNullOrEmpty(url) ? null : $"{url}#page={page}";
    }

    #endregion

    public bool DeleteResource(Guid resourceId)
    {
        bool res = false;

        ResourceDto resDel = null;
        foreach (var item in Model.Resources)
        {
            if (item.ResourceId == resourceId)
            {
                resDel = item;
                break;
            }
        }

        if (resDel != null)
        {
            if (resDel.IsNew())
            {
                Model.Resources.Remove(resDel);                
                var fullPathRec = Path.Combine(Service.RepositoryRef.ResourcesContainerRootPath, resDel.Container, resDel.Name);
                if (File.Exists(fullPathRec))
                    File.Delete(fullPathRec);
            }
            else
                resDel.SetIsDeleted(true);
            res = true;
        }
 
        return res;
    }

    public void FinalizeAndPostItEdit()
    {
        OnPostItEdit();
        Finalize();
    }

    public void CleanView()
    {
        View.CleanView();
    }

    // Prints everything about the note as the user is seeing it in the editor, including changes not
    // saved yet (flagged in the report), through the report preview (print or save as PDF).
    public async Task PrintNote()
    {
        try
        {
            View.RefreshModel();

            var result = await ReportPreviewCtrl.ShowAsync(Store, Service, async () =>
            {
                using (new WaitCursor())
                {
                    var data = await NoteDetailReportData.CreateAsync(ServiceRef?.Service, ServiceRef?.RepositoryRef,
                        new ClientWinReportResources(ServiceRef), Model, unsavedChanges: Model.IsDirty(), Store.Logger);
                    return NoteDetailReport.Build(data, DateTime.Now);
                }
            }, ServiceRef?.RepositoryRef?.ResourcesContainerRootPath);
            if (!result.IsValid)
                View.ShowInfo(string.Format(WinTexts.Management_TheNoteCouldNotBePrinted, result.ErrorMessage));
        }
        catch (Exception ex)
        {
            Store.Logger?.LogError(ex, "PrintNote: {message}", ex.Message);
            View.ShowInfo(string.Format(WinTexts.Management_TheNoteCouldNotBePrinted, ex.Message));
        }
    }

    public async Task RunCode(bool runInNewTask = true)
    {
        var m = (NoteDto)Model;
        await Store.RunCode(m, Service, runInNewTask, this);
    }

    public async Task RunCodeInStdOutConsole()
    {
        var m = (NoteDto)Model;
        var executed = await Store.RunCodeInStdOutConsole(m, Service, this);
        if (!executed)
            View.ShowInfo(WinTexts.NoteEditor_ThisNoteSScriptTypeDoes);
    }

    public async Task<NoteDto> GetCatalogTemplate()
    {        
        var assistantServiceRef = Store.GetAssistantServiceRef() ?? ServiceRef;
        return (await Store.GetCatalogItem(assistantServiceRef, KntConst.TemplateTag, WinTexts.NoteEditor_SelectTemplate));
    }

    public async Task<NoteDto> GetCatalogCode()
    {        
        var assistantServiceRef = Store.GetAssistantServiceRef() ?? ServiceRef;
        return (await Store.GetCatalogItem(assistantServiceRef, KntConst.CodeTag, WinTexts.NoteEditor_SelectCodeSnippet));
    }

    public async Task ExecKNoteAssistant()
    {
        // A KNote assistant is a KntScript script: running it takes the role any script does.
        if (!Store.CheckCanRunScripts())
            return;

        var assistantServiceRef = Store.GetAssistantServiceRef() ?? ServiceRef;
        var catalogItem = await Store.GetCatalogItem(assistantServiceRef, KntConst.AssistantTag, WinTexts.AIAssistant_SelectKNoteAssistant);
        if (catalogItem == null)                    
            return;  // Action cancelled.
        
        var kntScript = new KntSEngine(new InOutDeviceForm(), new KNoteScriptLibrary(Store));
        var assistantInfo = new KntAssistantInfo();
        var assistantScript = "";
        
        try
        {
            NoteDto codeInfo;
            string err = "";
            
            assistantInfo = JsonSerializer.Deserialize<KntAssistantInfo>(catalogItem.Description);
            
            if (assistantInfo.AssistantScriptNumber != 0)
            {
                codeInfo = (await assistantServiceRef.Service.Notes.GetAsync(assistantInfo.AssistantScriptNumber)).Entity;
                if (codeInfo == null)
                    err = WinTexts.AIAssistant_TheAssistantCannotBeRunThe;
            }
            else
            {
                codeInfo = (await assistantServiceRef.Service.Notes.GetAsync(catalogItem.NoteId)).Entity;
                if (codeInfo == null)
                    err = WinTexts.AIAssistant_TheAssistantCannotBeRunThe2;
            }

            if(string.IsNullOrEmpty(err))
                assistantScript = codeInfo.Script;
            else
            {
                View.ShowInfo(err);
                return;
            }
        }
        catch
        {            
            assistantInfo.User = catalogItem.Description;         
        }

        // Inject variables for KntScript
        if (!string.IsNullOrEmpty(assistantInfo.System))
            kntScript.AddVar("_rootSystemChat", assistantInfo.System);
        else
            kntScript.AddVar("_rootSystemChat", KntConst.DefaultRootSystemChat);
        if (string.IsNullOrEmpty(assistantInfo.User))
            assistantInfo.User = "";
        kntScript.AddVar("_promptChat", assistantInfo.User);             
        kntScript.AddVar("_knote", Model);

        try
        {
            using (KNote.Service.Core.KntHistoryOrigin.Begin(EnumHistoryOrigin.Script)) // its changes are the script's (history, H11)
                kntScript.Run(assistantScript);
        }
        catch (Exception ex)
        {
            View.ShowInfo(string.Format(WinTexts.AIAssistant_TheAssistantCannotBeRun, ex.Message));
        }
    }

    #endregion
}
