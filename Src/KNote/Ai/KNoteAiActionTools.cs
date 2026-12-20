using System.ComponentModel;
using System.Globalization;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Service.Core;
using Microsoft.Extensions.AI;
using KNote.Ai.Resources;

namespace KNote.Ai;

// The tools that act on the repository (KNote Atlas, D2, D10). What needs the user's confirmation does nothing here: the tool
// adds it to the actions of the turn (TurnActions) as proposed and tells the model so; when the turn ends the app shows the
// card, and what is accepted is run by ExecuteActionsAsync, not by the model. Creating something new is done at once, and so
// is what the user approved for this conversation or a change to a note created in it.
public partial class KNoteAiTools
{
    private const int MaxCardText = 500;
    private static string EmailAlarmNotice => AiTexts.AiActionTools_SentOnlyIfKNoteSEmail;

    private readonly HashSet<string> _autoApprovedKinds = new();
    private readonly HashSet<Guid> _newNoteIds = new();
    private List<AiActionDto> _earlierActions = new();
    private List<AiChatAttachmentDto> _attachments = new();
    private List<AiChatAttachmentDto> _lastAttachments = new();
    private Guid _sessionNoteId;

    // The actions of the running turn, for the turn that the app keeps.
    public List<AiActionDto> TurnActions { get; private set; } = new();

    // The images looked at in the running turn: the streamer gives them to the model after the result of the tool.
    public AiToolImages TurnImages { get; private set; } = new();

    // Whether the model of the turn sees images: without it, view_note_images is not offered.
    public bool ModelSeesImages { get; set; } = true;

    // Before each turn: the Server keeps nothing between them, so all it depends on comes with the conversation.
    public void BeginTurn(IEnumerable<AiChatTurnDto> history, IEnumerable<string> autoApprovedKinds, Guid sessionNoteId = default,
        IReadOnlyList<AiChatAttachmentDto> attachments = null)
    {
        TurnActions = new List<AiActionDto>();
        TurnImages = new AiToolImages();
        _sessionNoteId = sessionNoteId;
        var earlier = (history ?? Enumerable.Empty<AiChatTurnDto>()).Where(t => t.Attachments.Count > 0).ToList();
        _attachments = earlier.SelectMany(t => t.Attachments).Concat(attachments ?? Array.Empty<AiChatAttachmentDto>()).ToList();
        _lastAttachments = (attachments?.Count > 0 ? attachments : earlier.LastOrDefault()?.Attachments ?? new List<AiChatAttachmentDto>()).ToList();
        _earlierActions = (history ?? Enumerable.Empty<AiChatTurnDto>()).SelectMany(t => t.Actions).ToList();
        _autoApprovedKinds.Clear();
        _autoApprovedKinds.UnionWith(autoApprovedKinds ?? Enumerable.Empty<string>());
        _newNoteIds.Clear();
        _newNoteIds.UnionWith(AiActionRules.NewNoteIds(history));
    }

    // What the user accepted in the card, one by one: one that fails does not stop the others.
    public async Task ExecuteActionsAsync(IEnumerable<AiActionDto> actions)
    {
        foreach (var action in actions)
            await ExecuteActionAsync(_service, action);
    }

    private async Task ExecuteActionAsync(IKntService service, AiActionDto action)
    {
        // It changes no note: the application starts it in the background (2.1b2b, 6.2).
        if (AiActionRules.StartsRun(action.Kind))
        {
            await StartRunAsync(service, action);
            return;
        }

        if (action.NoteId is Guid noteId && !_host.CanChangeNote(noteId))
        {
            action.Status = EnumAiActionStatus.Failed;
            action.Result = AiTexts.AiActionTools_TheNoteIsOpenInAn;
            return;
        }

        await KntAiActionExecutor.ExecuteAsync(service, action);

        if (action.Status == EnumAiActionStatus.Done && action.Kind != AiActionRules.CreateNote && action.NoteId is Guid changed)
            _host.OnNoteChanged(service, changed);
    }

    private IEnumerable<AITool> GetActionTools()
    {
        yield return AIFunctionFactory.Create(CreateNoteAsync, new AIFunctionFactoryOptions
        {
            Name = AiActionRules.CreateNote,
            Description = "Creates and saves a new note, in the folder asked for or else in the default one. Use it when the user " +
                "asks to write something down in a note of a folder; for a quick task or reminder, create_task. It is done at once."
        });

        yield return AIFunctionFactory.Create(AppendToNoteAsync, new AIFunctionFactoryOptions
        {
            Name = AiActionRules.AppendToNote,
            Description = "Adds text at the end of an existing note, without touching what it has. To change what it has, " +
                AiActionRules.ReplaceNoteText + ". It is proposed to the user, who has to confirm it: until then it is not done."
        });

        yield return AIFunctionFactory.Create(ReplaceNoteTextAsync, new AIFunctionFactoryOptions
        {
            Name = AiActionRules.ReplaceNoteText,
            Description = "Replaces the whole text of an existing note with a new one: nothing of what it has now stays. Only when the user " +
                "asks to replace or rewrite the text of a note. It is proposed to the user, who has to confirm it: until then it " +
                "is not done."
        });

        yield return AIFunctionFactory.Create(MoveNoteAsync, new AIFunctionFactoryOptions
        {
            Name = AiActionRules.MoveNote,
            Description = "Moves an existing note to another folder. It is proposed to the user, who has to confirm it: until then " +
                "it is not done."
        });

        yield return AIFunctionFactory.Create(AttachFileAsync, new AIFunctionFactoryOptions
        {
            Name = AiActionRules.AttachFile,
            Description = "Attaches to an existing note an image or a file that the user attached to this conversation. To do it in " +
                "a new note, create it first with create_note. It is proposed to the user, who has to confirm it: until then it is " +
                "not done."
        });

        yield return AIFunctionFactory.Create(OpenNoteEditorAsync, new AIFunctionFactoryOptions
        {
            Name = AiActionRules.OpenNoteEditor,
            Description = "Opens the edit form of an existing note, for the user to see it or change it by hand. Use it when the " +
                "user asks to open a note or to see it in its form; to open a new one, create it first with create_note. It " +
                "changes nothing and it is done at once."
        });

        yield return AIFunctionFactory.Create(SetTagsAsync, new AIFunctionFactoryOptions
        {
            Name = AiActionRules.SetTags,
            Description = "Adds tags to an existing note or removes them. It is proposed to the user, who has to confirm it: until " +
                "then it is not done."
        });

        yield return AIFunctionFactory.Create(AddTaskAsync, new AIFunctionFactoryOptions
        {
            Name = AiActionRules.AddTask,
            Description = "Adds a task to an existing note, for the user or for somebody else. For a task that belongs to no note, " +
                "create_task. It is proposed to the user, who has to confirm it: until then it is not done."
        });

        yield return AIFunctionFactory.Create(AddAlarmAsync, new AIFunctionFactoryOptions
        {
            Name = AiActionRules.AddAlarm,
            Description = "Adds to a note an alarm that KNote shows to the user at a date and time. To send it by email, " +
                AiActionRules.AddEmailAlarm + ". It is proposed to the user, who has to confirm it: until then it is not done."
        });

        yield return AIFunctionFactory.Create(AddEmailAlarmAsync, new AIFunctionFactoryOptions
        {
            Name = AiActionRules.AddEmailAlarm,
            Description = "Adds to a note an alarm that is sent to the user by email at a date and time. Only when the user asks for " +
                "an email. It is proposed to the user, who has to confirm it: until then it is not done."
        });

        yield return AIFunctionFactory.Create(SetAttributeAsync, new AIFunctionFactoryOptions
        {
            Name = AiActionRules.SetAttribute,
            Description = "Changes the value of an attribute of an existing note. It is proposed to the user, who has to confirm it: " +
                "until then it is not done."
        });

        yield return AIFunctionFactory.Create(RelateNotesAsync, new AIFunctionFactoryOptions
        {
            Name = AiActionRules.RelateNotes,
            Description = "Relates a note to another one. It is proposed to the user, who has to confirm it: until then it is not done."
        });

        yield return AIFunctionFactory.Create(CreateFolderAsync, new AIFunctionFactoryOptions
        {
            Name = AiActionRules.CreateFolder,
            Description = "Creates a new folder, inside the one asked for or else inside Home. It is proposed to the user, who has to " +
                "confirm it: until then it is not done, and a note cannot go in it yet."
        });

        yield return GetProcessDocumentTool();

        foreach (var tool in GetKnowledgeActionTools())
            yield return tool;
    }

    private async Task<bool> CanActAsync()
    {
        try
        {
            return await _service.GetCurrentUserRoleAsync() >= AiActionRules.MinRole;
        }
        catch (Exception)
        {
            return false;
        }
    }

    [Description("Creates and saves a new note.")]
    private async Task<string> CreateNoteAsync(
        [Description("Short title of the note.")]
        string topic,
        [Description("The text of the note, in Markdown, written out in full.")]
        string content,
        [Description("The folder of the note: its name, its path or its number. By default, the default folder.")]
        string folder = null,
        [Description("Tags of the note.")]
        string[] tags = null)
    {
        if (string.IsNullOrWhiteSpace(topic))
            return "Error: topic is required and cannot be empty.";

        IKntService service;
        FolderInfoDto target;
        if (!string.IsNullOrWhiteSpace(folder))
        {
            var (folders, foldersError) = await GetFoldersAsync();
            if (foldersError != null)
                return foldersError;
            var (found, findError) = folders.Find(folder);
            if (findError != null)
                return findError;
            (service, target) = (_service, found);
        }
        else
        {
            var destination = await _host.GetNewNoteDestinationAsync();
            if (destination?.Service == null || destination.Folder == null)
                return "Error: no default repository/folder is configured in this KNote instance.";
            (service, target) = (destination.Service, destination.Folder);
        }

        var action = new AiActionDto
        {
            Kind = AiActionRules.CreateNote,
            Text = string.Format(AiTexts.AiActionTools_CreateTheNote, topic),
            Topic = topic,
            Content = content,
            FolderId = target.FolderId,
            AddTags = tags?.ToList()
        };
        if (AiActionRules.IsRepeated(action, TurnActions, _earlierActions))
            return Repeated(action);

        TurnActions.Add(action);
        await ExecuteActionAsync(service, action);
        if (action.Status != EnumAiActionStatus.Done)
            return $"Error: {action.Result}";

        _newNoteIds.Add(action.NoteId.Value);
        _host.OnNoteCreated(service, new NoteExtendedDto { NoteId = action.NoteId.Value, NoteNumber = action.NoteNumber.Value, Topic = topic }, openEditor: false);
        return $"Done: created the note #{action.NoteNumber}. It is saved, and its edit form is not open: call {AiActionRules.OpenNoteEditor} " +
            "only if the user asked to open or see it.";
    }

    [Description("Proposes adding text at the end of a note.")]
    private async Task<string> AppendToNoteAsync(
        [Description("The note's NoteNumber (a short integer, e.g. 123).")]
        int noteNumber,
        [Description("The text to add, in Markdown, written out in full.")]
        string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return "Error: content is required and cannot be empty.";

        var (note, error) = await FindChangeableNoteAsync(noteNumber);
        if (error != null)
            return error;

        return await ProposeAsync(new AiActionDto
        {
            Kind = AiActionRules.AppendToNote,
            Text = string.Format(AiTexts.AiActionTools_AddTo, noteNumber, note.Topic, Shown(content)),
            NoteId = note.NoteId,
            NoteNumber = noteNumber,
            Content = content
        });
    }

    [Description("Proposes replacing the whole text of a note.")]
    private async Task<string> ReplaceNoteTextAsync(
        [Description("The note's NoteNumber (a short integer, e.g. 123).")]
        int noteNumber,
        [Description("The whole new text of the note, in Markdown, written out in full: what is not here is lost.")]
        string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return "Error: content is required and cannot be empty.";

        var (note, error) = await FindChangeableNoteAsync(noteNumber);
        if (error != null)
            return error;

        if (AssistantKnowledgeRules.ReplaceError(note.NoteTypeDto?.Name) is string replaceError)
            return $"Error: {replaceError}";

        var stamp = AiActionRules.TextStamp(note.Description);
        var text = KntAiActionExecutor.NoteText(_service, note, content);
        if (AiActionRules.TextStamp(text) == stamp)
            return $"Error: the note #{noteNumber} already has that text.";

        return await ProposeAsync(new AiActionDto
        {
            Kind = AiActionRules.ReplaceNoteText,
            Text = string.Format(AiTexts.AiActionTools_ReplaceTheWholeTextOfCharacters, noteNumber, note.Topic, note.Description?.Length ?? 0, text.Length),
            NoteId = note.NoteId,
            NoteNumber = noteNumber,
            Content = content,
            TextStamp = stamp
        });
    }

    [Description("Proposes moving a note to another folder.")]
    private async Task<string> MoveNoteAsync(
        [Description("The note's NoteNumber (a short integer, e.g. 123).")]
        int noteNumber,
        [Description("The folder it goes to: its name, its path or its number.")]
        string folder)
    {
        var (note, error) = await FindChangeableNoteAsync(noteNumber);
        if (error != null)
            return error;

        var (folders, foldersError) = await GetFoldersAsync();
        if (foldersError != null)
            return foldersError;

        var (target, findError) = folders.Find(folder);
        if (findError != null)
            return findError;
        if (target.FolderId == note.FolderId)
            return $"Error: the note #{noteNumber} is already in {folders.Path(target.FolderId)}.";

        return await ProposeAsync(new AiActionDto
        {
            Kind = AiActionRules.MoveNote,
            Text = string.Format(AiTexts.AiActionTools_MoveFromTo, noteNumber, note.Topic, folders.Path(note.FolderId), folders.Path(target.FolderId)),
            NoteId = note.NoteId,
            NoteNumber = noteNumber,
            FolderId = target.FolderId
        });
    }

    [Description("Proposes attaching a file of this conversation to a note.")]
    private async Task<string> AttachFileAsync(
        [Description("The note's NoteNumber (a short integer, e.g. 123).")]
        int noteNumber,
        [Description("The name of the file. By default, the one of the last message, if it had only one.")]
        string fileName = null)
    {
        var (file, fileError) = AiAttachmentRules.FindAttachment(_attachments, _lastAttachments, fileName);
        if (fileError != null)
            return fileError;

        var (note, error) = await FindChangeableNoteAsync(noteNumber);
        if (error != null)
            return error;

        return await ProposeAsync(new AiActionDto
        {
            Kind = AiActionRules.AttachFile,
            Text = string.Format(AiTexts.AiActionTools_AttachTo, file.FileName, noteNumber, note.Topic),
            NoteId = note.NoteId,
            NoteNumber = noteNumber,
            SessionNoteId = _sessionNoteId,
            ResourceId = file.ResourceId
        });
    }

    [Description("Opens the edit form of a note.")]
    private async Task<string> OpenNoteEditorAsync(
        [Description("The note's NoteNumber (a short integer, e.g. 123).")]
        int noteNumber)
    {
        var (note, error) = await FindCitedNoteAsync(noteNumber);
        if (error != null)
            return error;

        _host.OpenNoteEditor(_service, note);
        return $"Done: the edit form of the note #{noteNumber} ({note.Topic}) is open for the user. Just say so, in one short line.";
    }

    [Description("Proposes adding or removing tags of a note.")]
    private async Task<string> SetTagsAsync(
        [Description("The note's NoteNumber (a short integer, e.g. 123).")]
        int noteNumber,
        [Description("The tags to add.")]
        string[] add = null,
        [Description("The tags to remove.")]
        string[] remove = null)
    {
        if (!(add?.Length > 0) && !(remove?.Length > 0))
            return "Error: this call has no tags. Say which ones in add or in remove.";

        var (note, error) = await FindChangeableNoteAsync(noteNumber);
        if (error != null)
            return error;

        if (AiActionRules.ChangeTags(note.Tags, add, remove) == AiActionRules.ChangeTags(note.Tags, null, null))
            return "Error: that does not change the tags of the note.";

        var added = add?.Length > 0 ? string.Join(", ", add.Select(t => $"*{t}*")) : null;
        var removed = remove?.Length > 0 ? string.Join(", ", remove.Select(t => $"*{t}*")) : null;
        var text = added != null && removed != null ? string.Format(AiTexts.Action_TagsAddAndRemove, noteNumber, note.Topic, added, removed)
            : added != null ? string.Format(AiTexts.Action_TagsAdd, noteNumber, note.Topic, added)
            : string.Format(AiTexts.Action_TagsRemove, noteNumber, note.Topic, removed);

        return await ProposeAsync(new AiActionDto
        {
            Kind = AiActionRules.SetTags,
            Text = text,
            NoteId = note.NoteId,
            NoteNumber = noteNumber,
            AddTags = add?.ToList(),
            RemoveTags = remove?.ToList()
        });
    }

    [Description("Proposes adding a task to a note.")]
    private async Task<string> AddTaskAsync(
        [Description("The note's NoteNumber (a short integer, e.g. 123).")]
        int noteNumber,
        [Description("What has to be done.")]
        string description,
        [Description("Who does it: a user name or a full name. By default, the user of this conversation.")]
        string user = null,
        [Description("When it should be finished, as yyyy-MM-dd.")]
        string dueDate = null)
    {
        if (string.IsNullOrWhiteSpace(description))
            return "Error: description is required and cannot be empty.";

        var (note, error) = await FindChangeableNoteAsync(noteNumber);
        if (error != null)
            return error;

        var (assignee, userError) = await FindAssigneeAsync(user);
        if (userError != null)
            return userError;

        DateTime? due = null;
        if (!string.IsNullOrWhiteSpace(dueDate))
        {
            if (!DateTime.TryParse(dueDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
                return $"Error: '{dueDate}' is not a date. Use yyyy-MM-dd.";
            due = date;
        }

        var by = due != null ? string.Format(AiTexts.AiActionTools_By, AiActionRules.DateText(due.Value, withTime: false)) : "";
        return await ProposeAsync(new AiActionDto
        {
            Kind = AiActionRules.AddTask,
            Text = string.Format(AiTexts.AiActionTools_TaskOnFor, noteNumber, note.Topic, UserText(assignee), by, Shown(description)),
            NoteId = note.NoteId,
            NoteNumber = noteNumber,
            UserId = assignee.UserId,
            Content = description,
            Date = due
        });
    }

    [Description("Proposes adding an alarm to a note.")]
    private Task<string> AddAlarmAsync(
        [Description("The note's NoteNumber (a short integer, e.g. 123).")]
        int noteNumber,
        [Description("The text of the alarm.")]
        string message,
        [Description("When it goes off, as yyyy-MM-dd HH:mm. Work out the date from today's.")]
        string when = null,
        [Description("Instead of when: in how many minutes from now it goes off, for \"in two hours\".")]
        int? minutesFromNow = null,
        [Description("How it repeats: none, daily, weekly, monthly or yearly. By default, none.")]
        string repeat = null) =>
        ProposeAlarmAsync(AiActionRules.AddAlarm, AiTexts.AiActionTools_Alarm, "", noteNumber, message, when, minutesFromNow, repeat);

    [Description("Proposes adding an alarm sent by email to a note.")]
    private Task<string> AddEmailAlarmAsync(
        [Description("The note's NoteNumber (a short integer, e.g. 123).")]
        int noteNumber,
        [Description("The text of the alarm.")]
        string message,
        [Description("When it is sent, as yyyy-MM-dd HH:mm. Work out the date from today's.")]
        string when = null,
        [Description("Instead of when: in how many minutes from now it is sent, for \"in two hours\".")]
        int? minutesFromNow = null,
        [Description("How it repeats: none, daily, weekly, monthly or yearly. By default, none.")]
        string repeat = null) =>
        ProposeAlarmAsync(AiActionRules.AddEmailAlarm, AiTexts.AiActionTools_EmailAlarm, EmailAlarmNotice, noteNumber, message, when, minutesFromNow, repeat);

    private async Task<string> ProposeAlarmAsync(string kind, string name, string notice, int noteNumber, string message, string when,
        int? minutesFromNow, string repeat)
    {
        if (string.IsNullOrWhiteSpace(message))
            return "Error: message is required and cannot be empty.";

        var (note, error) = await FindChangeableNoteAsync(noteNumber);
        if (error != null)
            return error;

        var (date, dateError) = AiActionRules.AlarmDate(when, minutesFromNow, DateTime.Now);
        if (dateError != null)
            return dateError;

        var (type, repeatError) = AiActionRules.AlarmRepeat(repeat);
        if (repeatError != null)
            return repeatError;

        return await ProposeAsync(new AiActionDto
        {
            Kind = kind,
            Text = string.Format(AiTexts.AiActionTools_On, name, noteNumber, note.Topic, AiActionRules.DateText(date.Value), AiActionRules.AlarmRepeatText(type.Value), Shown(message), notice),
            NoteId = note.NoteId,
            NoteNumber = noteNumber,
            Content = message,
            Date = date,
            AlarmType = type
        });
    }

    [Description("Proposes changing the value of an attribute of a note.")]
    private async Task<string> SetAttributeAsync(
        [Description("The note's NoteNumber (a short integer, e.g. 123).")]
        int noteNumber,
        [Description("The name of the attribute.")]
        string attribute,
        [Description("Its new value. A date as yyyy-MM-dd HH:mm, and yes or no for a boolean.")]
        string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "Error: value is required and cannot be empty.";

        var (note, error) = await FindChangeableNoteAsync(noteNumber);
        if (error != null)
            return error;

        var attributes = (note.KAttributesDto ?? new List<NoteKAttributeDto>()).Where(a => !a.Disabled).ToList();
        var wanted = GlossaryTable.Normalize(attribute);
        var found = attributes.FirstOrDefault(a => GlossaryTable.Normalize(a.Name) == wanted);
        if (found == null)
            return attributes.Count == 0
                ? $"Error: the note #{noteNumber} has no attributes."
                : $"Error: the note #{noteNumber} has no attribute '{attribute}'. Its attributes are: {Options(attributes.Select(a => a.Name))}.";

        List<string> values = null;
        if (found.KAttributeDataType is EnumKAttributeDataType.TabulatedValue or EnumKAttributeDataType.TagsValue)
        {
            var response = await _service.KAttributes.GetKAttributeTabulatedValuesAsync(found.KAttributeId);
            if (!response.IsValid)
                return $"Error reading the values of the attribute: {response.ErrorMessage}";
            values = (response.Entity ?? new List<KAttributeTabulatedValueDto>()).Select(v => v.Value).ToList();
        }

        var (newValue, valueError) = AiActionRules.AttributeValue(found.KAttributeDataType, value, values);
        if (valueError != null)
            return valueError;
        if (newValue == found.Value)
            return $"Error: {found.Name} of the note #{noteNumber} already has that value.";

        var before = string.IsNullOrEmpty(found.Value) ? AiTexts.AiActionTools_Empty : found.Value;
        return await ProposeAsync(new AiActionDto
        {
            Kind = AiActionRules.SetAttribute,
            Text = string.Format(AiTexts.AiActionTools_Of, found.Name, noteNumber, note.Topic, Shown(before), Shown(newValue)),
            NoteId = note.NoteId,
            NoteNumber = noteNumber,
            AttributeId = found.KAttributeId,
            Value = newValue
        });
    }

    [Description("Proposes relating a note to another one.")]
    private async Task<string> RelateNotesAsync(
        [Description("The NoteNumber of the note the relation goes from.")]
        int noteNumber,
        [Description("The NoteNumber of the note it goes to.")]
        int relatedNoteNumber,
        [Description("The type of the relation, only if the user says one.")]
        string relationType = null)
    {
        if (noteNumber == relatedNoteNumber)
            return "Error: a note cannot be related to itself.";

        var (note, error) = await FindChangeableNoteAsync(noteNumber);
        if (error != null)
            return error;

        var (target, targetError) = await FindCitedNoteAsync(relatedNoteNumber);
        if (targetError != null)
            return targetError;

        var (type, typeError) = await FindTraceNoteTypeAsync(relationType);
        if (typeError != null)
            return typeError;

        var asType = type != null ? string.Format(AiTexts.AiActionTools_As, type.Name) : "";
        return await ProposeAsync(new AiActionDto
        {
            Kind = AiActionRules.RelateNotes,
            Text = string.Format(AiTexts.AiActionTools_RelateTo, noteNumber, note.Topic, relatedNoteNumber, target.Topic, asType),
            NoteId = note.NoteId,
            NoteNumber = noteNumber,
            TargetNoteId = target.NoteId,
            TraceNoteTypeId = type?.TraceNoteTypeId
        });
    }

    [Description("Proposes creating a folder.")]
    private async Task<string> CreateFolderAsync(
        [Description("The name of the new folder.")]
        string name,
        [Description("The folder it goes in: its name, its path or its number. By default, Home.")]
        string parent = null)
    {
        var (folders, foldersError) = await GetFoldersAsync();
        if (foldersError != null)
            return foldersError;

        Guid parentId;
        if (!string.IsNullOrWhiteSpace(parent))
        {
            var (found, findError) = folders.Find(parent);
            if (findError != null)
                return findError;
            parentId = found.FolderId;
        }
        else
        {
            var home = await _service.Folders.GetHomeAsync();
            if (!home.IsValid || home.Entity == null)
                return $"Error reading the Home folder: {home.ErrorMessage}";
            parentId = home.Entity.FolderId;
        }

        var error = await KntAiActionExecutor.GetNewFolderErrorAsync(_service, parentId, name);
        if (error != null)
            return $"Error: {error}";

        return await ProposeAsync(new AiActionDto
        {
            Kind = AiActionRules.CreateFolder,
            Text = string.Format(AiTexts.AiActionTools_CreateTheFolderIn, name.Trim(), folders.Path(parentId)),
            FolderId = parentId,
            Topic = name.Trim()
        });
    }

    private static string Shown(string text) => text.Length > MaxCardText ? text[..MaxCardText] + "…" : text;

    private static string Repeated(AiActionDto action) =>
        $"Nothing to do, it was already proposed or done: {action.Text}. Do not call this tool again for it.";

    // The user of a task: the one named or, without a name, the user of the conversation.
    private async Task<(UserDto User, string Error)> FindAssigneeAsync(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            var current = await _service.GetCurrentUserAsync();
            return current != null ? (current, null) : (null, "Error: the user of this conversation is not known. Say who does the task.");
        }

        var (userId, error) = await FindUserAsync(name);
        if (error != null)
            return (null, error);

        var user = await _service.Users.GetAsync(userId.Value);
        return user.IsValid ? (user.Entity, null) : (null, $"Error reading the user: {user.ErrorMessage}");
    }

    private async Task<(TraceNoteTypeDto Type, string Error)> FindTraceNoteTypeAsync(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return (null, null);

        var response = await _service.TraceNoteTypes.GetAllAsync();
        if (!response.IsValid)
            return (null, $"Error reading the types of relation: {response.ErrorMessage}");

        // KNote Atlas, stage 3b (B1): the types of KNote (@DerivedFrom, the suggestions) are never a relation of a person.
        var types = (response.Entity ?? new List<TraceNoteTypeDto>()).Where(t => !KntConst.IsKNoteTraceNoteType(t.Name)).ToList();
        var wanted = GlossaryTable.Normalize(name);
        var found = types.FirstOrDefault(t => GlossaryTable.Normalize(t.Name) == wanted);
        return found != null
            ? (found, null)
            : (null, $"Error: there is no type of relation '{name}'. The types are: {Options(types.Select(t => t.Name))}.");
    }

    private async Task<(NoteMinimalDto Note, string Error)> FindCitedNoteAsync(int noteNumber)
    {
        var cited = await _service.Notes.GetCitedNoteAsync(noteNumber);
        if (!cited.IsValid)
            return (null, $"Error getting note: {cited.ErrorMessage}");
        return cited.Entity != null ? (cited.Entity, null) : (null, $"Error: {KntAiActionExecutor.NoteNotFound}");
    }

    private async Task<(NoteDto Note, string Error)> FindChangeableNoteAsync(int noteNumber)
    {
        var (cited, citedError) = await FindCitedNoteAsync(noteNumber);
        if (citedError != null)
            return (null, citedError);

        var (note, error) = await KntAiActionExecutor.GetChangeableNoteAsync(_service, cited.NoteId);
        return error != null ? (null, $"Error: {error}") : (note, null);
    }

    private async Task<string> ProposeAsync(AiActionDto action)
    {
        if (AiActionRules.IsRepeated(action, TurnActions, _earlierActions))
            return Repeated(action);

        var minRole = AiActionRules.MinRoleOf(action.Kind);
        if (!(await _service.GetCurrentUserRoleAsync() >= minRole))
            return $"Error: the role of the user does not allow it, it needs {minRole}. Tell the user so.";

        TurnActions.Add(action);

        var onNewNote = action.NoteId is Guid noteId && _newNoteIds.Contains(noteId);
        if (AiActionRules.NeedsCard(action.Kind, _autoApprovedKinds.Contains(action.Kind), onNewNote))
            return $"Proposed, NOT done yet: {action.Text}. KNote is showing the user a card with Accept and Reject buttons for it. " +
                "Do not ask anything about it: just say, in one short line, that it is waiting in the card.";

        await ExecuteActionAsync(_service, action);
        // The history shows the model saying that an accepted action was waiting in its card, so it has to be told that this one is not.
        return action.Status == EnumAiActionStatus.Done
            ? $"Done: {action.Text}. It is already done, without a card: nothing is waiting for the user. Do not mention any card " +
                "or confirmation: just say, in one short line, that it is done."
            : $"Error: {action.Result}";
    }
}
