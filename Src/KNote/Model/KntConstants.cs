using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using KNote.Model.Dto;
using KNote.Model.Resources;
using static System.Net.WebRequestMethods;

namespace KNote.Model;

public static class KntConst
{
    public static string AppName { get; } = "KNote";
    public static string AppDescription { get; } = "Another keynotes management";
    public static int DefaultFolderNumber { get; } = 1;
    public static string SupportedMimeTypes { get; } = @"image/jpeg;image/png;application/pdf;video/mp4;audio/mp3;text/plain";
    public static string HelpUrl { get; } = @"https://github.com/afumfer/KNote/blob/master/Docs/Manual.md";
    public static string GithubProject { get; } = @"https://github.com/afumfer/KNote";
    public static string License { get; private set; }
    public static string TagForMerging { get; private set; } = "[@NoteMerging]";    
    public static int MaxLenResourceFile { get; private set; } = 5120000;
    // The files of the notes' resources (KNote Atlas, stage 4, D6: 200 MB in both apps, also kept in the database); the
    // attachments of the assistant and the images of the chat room keep MaxLenResourceFile.
    public static long MaxLenNoteResourceFile { get; private set; } = 200L * 1024 * 1024;
    public static string VirtualHostNameToFolderMapping = @"https://knote.resources";
    // The names of these kinds, in the language of the interface (a new dictionary each time: never frozen in one language).
    public static Dictionary<EnumKAttributeDataType, string> KAttributes => new()
    {
        { EnumKAttributeDataType.String, KntTexts.AttributeType_String },
        { EnumKAttributeDataType.TextArea, KntTexts.AttributeType_TextArea },
        { EnumKAttributeDataType.Int, KntTexts.AttributeType_Integer },
        { EnumKAttributeDataType.Double, KntTexts.AttributeType_Double },
        { EnumKAttributeDataType.DateTime, KntTexts.AttributeType_DateTime },
        { EnumKAttributeDataType.Bool, KntTexts.AttributeType_Boolean },
        { EnumKAttributeDataType.TabulatedValue, KntTexts.AttributeType_TabulatedValue },
        { EnumKAttributeDataType.TagsValue, KntTexts.AttributeType_TagsValue }
    };

    public static Dictionary<EnumAlarmType, string> AlarmType => new()
    {
        { EnumAlarmType.Standard, KntTexts.AlarmType_Standard },
        { EnumAlarmType.Daily, KntTexts.AlarmType_Daily },
        { EnumAlarmType.Weekly, KntTexts.AlarmType_Weekly },
        { EnumAlarmType.Monthly, KntTexts.AlarmType_Monthly },
        { EnumAlarmType.Annual, KntTexts.AlarmType_Annual },
        { EnumAlarmType.InMinutes, KntTexts.AlarmType_InMinutes }
    };

    public static Dictionary<EnumNotificationType, string> NotificationType => new()
    {
        { EnumNotificationType.PostIt, KntTexts.NotificationType_PostIt },
        { EnumNotificationType.Email, KntTexts.NotificationType_Email },
        { EnumNotificationType.AppInfo, KntTexts.NotificationType_AppInfo },
        { EnumNotificationType.ExecuteKntScript, KntTexts.NotificationType_ExecuteKntScript }
    };

    public static Dictionary<EnumResourceKind, string> ResourceKind => new()
    {
        { EnumResourceKind.All, KntTexts.ResourceKind_All },
        { EnumResourceKind.Photos, KntTexts.ResourceKind_Photos },
        { EnumResourceKind.Documents, KntTexts.ResourceKind_Documents }
    };

    // As the screens say them; the notes of the extractions say them in English (ExtractionDocument.FormatName).
    public static Dictionary<EnumExtractionFormat, string> ExtractionFormat => new()
    {
        { EnumExtractionFormat.Synthesis, KntTexts.ExtractionFormat_Synthesis },
        { EnumExtractionFormat.StudyGuide, KntTexts.ExtractionFormat_StudyGuide },
        { EnumExtractionFormat.Catalog, KntTexts.ExtractionFormat_Catalog },
        { EnumExtractionFormat.Report, KntTexts.ExtractionFormat_Report },
        { EnumExtractionFormat.Timeline, KntTexts.ExtractionFormat_Timeline },
        { EnumExtractionFormat.StoryWithPhotos, KntTexts.ExtractionFormat_StoryWithPhotos }
    };

    public static Dictionary<EnumActionType, string> ActionType => new()
    {
        { EnumActionType.UserAlarm, KntTexts.ActionType_UserAlarm },
        { EnumActionType.NoteAlarm, KntTexts.ActionType_NoteAlarm },
        { EnumActionType.UserMessage, KntTexts.ActionType_UserMessage },
        { EnumActionType.NoteMessage, KntTexts.ActionType_NoteMessage },
        { EnumActionType.ScriptExecution, KntTexts.ActionType_ScriptExecution }
    };

    public static Dictionary<EnumRoles, string> Roles { get; private set; }
    public static Dictionary<EnumStatus, string> Status { get; private set; }

    // The types of the system people use in their own notes. Every type that starts with '@' is of the system: see SystemTypes, the catalog
    // with their descriptions (a new one goes there too).
    public static string TemplateTag { get; private set; } = "@Template";
    public static string PromptTag { get; private set; } = "@Prompt";
    public static string CodeTag { get; private set; } = "@Code";
    public static string IncludeCode { get; private set; } = "@IncludeCode";
    public static string AssistantTag { get; private set; } = "@Assistant";
    public static string DefaultRootSystemChat { get; private set; } = "You are a useful assistant.";

    // AI assistant sessions are persisted as notes of this NoteType, kept in this folder, with the provider
    // and model of the session in these two KAttributes of the type (see IKntAiSessionService).
    public static string ChatSessionsTag { get; private set; } = "@ChatSessions";
    public static string AiSessionsFolderName { get; private set; } = "AI Assistant sessions";
    public static string AiProviderAttributeName { get; private set; } = "AiProvider";
    public static string AiModelAttributeName { get; private set; } = "AiModel";

    // Chat room threads are persisted as notes of this NoteType, kept in this folder (see IKntChatRoomService).
    // The general thread is the one KntScript writes to when no other thread is given.
    public static string ChatRoomTag { get; private set; } = "@KNoteChatRoom";
    public static string ChatRoomFolderName { get; private set; } = "KNote Chat Room";
    public static string ChatRoomGeneralThreadTopic { get; private set; } = "General";

    // The filters of the notes the users save are notes of this NoteType, kept in this folder (see IKntSavedFilterService).
    public static string SavedFilterTag { get; private set; } = "@KNoteNotesFilter";
    public static string SavedFiltersFolderName { get; private set; } = "KNote Filters";

    // KNote Atlas keeps its own notes in this folder: the test queries of the search (one note of this NoteType) and the
    // reports of their evaluations (notes of this other one). Both are system notes: out of the semantic index.
    public static string AtlasFolderName { get; private set; } = "KNote Atlas";
    public static string TestQueriesTag { get; private set; } = "@KNoteTestQueries";
    public static string TestQueriesTopic { get; private set; } = "Search test queries";
    public static string SearchEvaluationTag { get; private set; } = "@KNoteSearchEvaluation";

    // The context KNote Atlas gives the AI (stage 1, chapters 19–21), in the same folder: the repository's profile and
    // glossary (one note of each type) and the customized instructions of each task (notes of this type, with these
    // attributes). Only ProjectManager and Admin save them (KntAtlasNotes.ProtectedNoteTypeNames).
    public static string ProfileTag { get; private set; } = "@KNoteProfile";
    public static string ProfileTopic { get; private set; } = "Repository profile";
    public static string GlossaryTag { get; private set; } = "@KNoteGlossary";
    public static string GlossaryTopic { get; private set; } = "Glossary";
    public static string TaskPromptTag { get; private set; } = "@KNoteTaskPrompt";
    public static string TaskPromptTaskAttributeName { get; private set; } = "Task";
    public static string TaskPromptModeAttributeName { get; private set; } = "Mode";
    public static string TaskPromptActiveAttributeName { get; private set; } = "Active";

    // The summaries KNote Atlas writes (stage 2): of a period, a subject or a long document. Not a system note type (D5): they
    // are searched, read, cited and corrected as any note, only left out of what is summarized (D4). Each one is related to
    // where it comes from with a trace note of this type (D17, D21).
    public static string SummaryTag { get; private set; } = "@KNoteSummary";
    public static string DerivedFromTraceNoteType { get; private set; } = "@DerivedFrom";
    // The relations KNote Atlas suggests (stage 3b, B1): a note cites another one with #123 (@Mentions) or both talk about the same
    // (@Similar), written only by the job «Suggested relations», and the pairs of notes a person dismissed (@Dismissed: not suggested
    // again). Read apart from the people's relations (B2), never noted in the history (B14).
    public static string MentionsTraceNoteType { get; private set; } = "@Mentions";
    public static string SimilarTraceNoteType { get; private set; } = "@Similar";
    public static string DismissedTraceNoteType { get; private set; } = "@Dismissed";

    // The relation types of KNote (B1): out of the pickers of the people's relations, never renamed or deleted, never noted in the
    // history. By their whole names: @IncludeCode is also a type of the system (SystemTypes), but people choose it in their relations.
    public static IReadOnlyList<string> KNoteTraceNoteTypeNames { get; } = new[]
    {
        DerivedFromTraceNoteType, MentionsTraceNoteType, SimilarTraceNoteType, DismissedTraceNoteType
    };

    // The ones only the job of the suggested relations writes, never a person (B2): out of the readings of always.
    public static IReadOnlyList<string> SuggestionTraceNoteTypeNames { get; } = new[]
    {
        MentionsTraceNoteType, SimilarTraceNoteType, DismissedTraceNoteType
    };

    public static bool IsKNoteTraceNoteType(string traceNoteTypeName) =>
        traceNoteTypeName != null && KNoteTraceNoteTypeNames.Contains(traceNoteTypeName);

    public static bool IsSuggestionTraceNoteType(string traceNoteTypeName) =>
        traceNoteTypeName != null && SuggestionTraceNoteTypeNames.Contains(traceNoteTypeName);
    // The folder of the period summaries (2.5, D5): not a system folder, they are notes as any other.
    public static string SummaryFolderName { get; private set; } = "KNote Summary";
    // The translations of a long document (CU-43, D21): as the summaries, notes of the people's own, with the translation attached.
    public static string TranslationTag { get; private set; } = "@KNoteTranslation";
    // The extractions of knowledge (stage 5, K30, CU-33/CU-34): as the summaries, notes of KNote, not of the system (K2): they are
    // searched, read and cited as any note, only left out of what is summarized and of the sources of another extraction.
    public static string ExtractionTag { get; private set; } = "@KNoteExtraction";
    // The knowledge base (stage 5, K1-K3): its cards are notes of KNote (K2), as the summaries, in the folder «KNote Knowledge Base», with
    // the attributes Classes (a TagsValue: its values come from the classes of the profile, only added by KNote) and State; its catalog
    // is a note of the system (K3), written by KNote without the AI, out of the index, the assistant, the citations and the history.
    public static string KnowledgeCardTag { get; private set; } = "@KNoteKnowledge";
    public static string KnowledgeCatalogTag { get; private set; } = "@KNoteKnowledgeCatalog";
    public static string KnowledgeFolderName { get; private set; } = "KNote Knowledge Base";
    public static string KnowledgeCatalogTopic { get; private set; } = "Knowledge base catalog";
    public static string KnowledgeClassesAttribute { get; private set; } = "Classes";
    public static string KnowledgeStateAttribute { get; private set; } = "State";
    public const string KnowledgeActive = "Active";
    public const string KnowledgeArchived = "Archived";
    // «Note relevance» (stage 2, chapter 30, D10): the corrections of the selection of the summaries made by people and the
    // classification of the doubtful notes by the AI, in the folder «KNote Atlas». Written by KNote, never by hand.
    public static string RelevanceTag { get; private set; } = "@KNoteRelevance";
    public static string RelevanceTopic { get; private set; } = "Note relevance";

    // The note types of KNote's own notes: out of the tasks panel, of the semantic index, of the tools of the AI and of the
    // citations (they only link users to those notes, keep private conversations or saved filters, or are KNote Atlas' test queries and
    // reports, which would find themselves, or the context it gives the AI: profile, glossary and task instructions, or the
    // relevance of the notes for the summaries).
    public static IReadOnlyList<string> SystemNoteTypeNames { get; } = new[]
    {
        ChatSessionsTag, ChatRoomTag, TestQueriesTag, SearchEvaluationTag, ProfileTag, GlossaryTag, TaskPromptTag, RelevanceTag,
        KnowledgeCatalogTag, SavedFilterTag
    };

    // The folders of those notes.
    public static IReadOnlyList<string> SystemFolderNames { get; } = new[] { AtlasFolderName, AiSessionsFolderName, ChatRoomFolderName, SavedFiltersFolderName };

    public static bool IsSystemNoteType(string noteTypeName) => noteTypeName != null && SystemNoteTypeNames.Contains(noteTypeName);

    // The notes KNote writes by itself, out of the history: the assistant's conversations, the chat room, the saved filters,
    // «Note relevance» and the evaluation reports. The system notes people write (profile, glossary, task instructions, test queries) are in it.
    public static IReadOnlyList<string> HistoryExcludedNoteTypeNames { get; } = new[]
    {
        ChatSessionsTag, ChatRoomTag, RelevanceTag, SearchEvaluationTag, KnowledgeCatalogTag, SavedFilterTag
    };

    // The most occurrences of alarms the alarms calendar of the web receives at once (AlarmsCalendarDto.Truncated).
    public const int MaxAlarmsCalendarOccurrences = 3000;

    // SystemValues rows (scope SYSTEM) kept by KntSchemaUpdater: the schema revision, and the repository's
    // name and id. The id is a Guid given to each database once, which ClientWin uses as its key.
    public static string SystemScope { get; private set; } = "SYSTEM";
    public static string DbVersionKey { get; private set; } = "DB_VERSION";
    public static string RepositoryNameKey { get; private set; } = "DB_REPOSITORYNAME";
    public static string RepositoryIdKey { get; private set; } = "DB_REPOSITORYID";

    // The mark of the citations of the notes (scope SYSTEM, protected; its own command, Admin): "#" (#123, without the row) or a few
    // letters and "#" (KN#123) where #123 already means something else in the notes (NoteCitationLinker).
    public static string NoteCitationMarkKey { get; private set; } = "NOTE_CITATION_MARK";

    // The history of the notes (scope SYSTEM, protected as the identity): its retention (HistoryRetentionDto, JSON) and the
    // date it started (H13, written by KntSchemaUpdater the first time: what happened before is not in it).
    public static string HistoryRetentionKey { get; private set; } = "HISTORY_RETENTION";
    public static string HistoryStartKey { get; private set; } = "HISTORY_START";

    // The table of the background jobs of a repository (KNote's job engine, J2), a protected scope as AI: the settings of the
    // periodic jobs (JobsSettingsDto, JSON; IKntService.Jobs, saved by an Admin) and the state of each one (JobStateDto, JSON, in
    // STATE:<kind>; only the engine writes it, with a conditional update, and it is never noted in the history).
    public static string JobsScope { get; private set; } = "JOBS";
    public static string JobsSettingsKey { get; private set; } = "SETTINGS";
    public static string JobsStateKeyPrefix { get; private set; } = "STATE:";

    // SystemValues rows (scope AI) with the AI models the repository declares (KNote Atlas, RepositoryAiModelsDto): every
    // installation working with it must use the same embedding model. Where each model runs is installation settings.
    // Only SystemValues.SaveRepositoryAiModelsAsync changes them.
    public static string AiScope { get; private set; } = "AI";
    public static string AiEmbedModelKey { get; private set; } = "AI_EMBED_MODEL";
    public static string AiEmbedDimsKey { get; private set; } = "AI_EMBED_DIMS";
    public static string AiEmbedQueryInstructionKey { get; private set; } = "AI_EMBED_QUERY_INSTRUCTION";
    public static string AiLlmModelKey { get; private set; } = "AI_LLM_MODEL";
    // How the semantic index is (SemanticIndexStateDto, JSON), kept by the indexer.
    public static string AiIndexStateKey { get; private set; } = "AI_INDEX_STATE";
    // The runs of «Process pending resources» (ResourceProcessingStateDto, JSON): the pace of the last one, for the estimates.
    public static string AiResourcesStateKey { get; private set; } = "AI_RESOURCES_STATE";
    // The summaries (KNote Atlas, stage 2, SummaryStateDto, JSON): the pace of each model, for the estimates (D18).
    public static string AiSummaryStateKey { get; private set; } = "AI_SUMMARY_STATE";
    // The suggested relations (KNote Atlas, stage 3b, B7, RelationsStateDto, JSON): where the job «Suggested relations» is (the changes
    // already seen, the rotation, the index its similar notes come from). Only the job writes it; never noted.
    public static string AiRelationsStateKey { get; private set; } = "AI_RELATIONS_STATE";
    // The scheduled summaries (KNote Atlas, stage 3b, B16, ScheduledSummariesDto, JSON): only ProjectManager reads and saves them, noted
    // with their values. Where each one is (ScheduledSummariesStateDto, JSON): only the job and «Run now» write it; never noted.
    public static string AiScheduledSummariesKey { get; private set; } = "AI_SCHEDULED_SUMMARIES";
    public static string AiScheduledSummariesStateKey { get; private set; } = "AI_SCHEDULED_SUMMARIES_STATE";
    // The settings of the knowledge base (stage 5, K36, KnowledgeSettingsDto, JSON): the language of the cards, their words and their
    // sources. Only ProjectManager saves them, noted with their values.
    public static string AiKnowledgeSettingsKey { get; private set; } = "AI_KNOWLEDGE_SETTINGS";
    // The candidates of the knowledge base (stage 5, K9, KnowledgeCandidatesDto, JSON): the subjects that could have a card, found by the job
    // «Knowledge base» once a day, and the ones a person proposed. What was dismissed (KnowledgeDismissedDto, JSON). Never noted.
    public static string AiKnowledgeCandidatesKey { get; private set; } = "AI_KNOWLEDGE_CANDIDATES";
    public static string AiKnowledgeDismissedKey { get; private set; } = "AI_KNOWLEDGE_DISMISSED";
    // The terms proposed for the glossary (stage 5, K22, GlossaryProposalsDto, JSON), by the AI when it writes a card or by a person, and
    // the ones dismissed. Never noted: what is noted is the change of the glossary when a person accepts one.
    public static string AiGlossaryProposalsKey { get; private set; } = "AI_GLOSSARY_PROPOSALS";

    // KNote Atlas, stage 2 (2.2, D2, D3): the noise policy (the note types and the folders left out of the summaries, by their
    // ids) and the two tags of a note that put it out or in. The tags start with '#': '@' is for KNote's note types. They are
    // the only tags of a note that KNote reads (whole, without case).
    public static string AiNoisePolicyKey { get; private set; } = "AI_NOISE_POLICY";
    public static string NoKnowledgeTag { get; private set; } = "#NoKnowledge";
    public static string KnowledgeTag { get; private set; } = "#Knowledge";

    // The description the apps give a resource made from an image pasted from the clipboard. Like the file name, it says
    // nothing of the resource: the semantic index leaves out the resources without a description of their own.
    public static string ClipboardImageResourceDescription { get; private set; } = "Image inserted from clipboard.";

    // The claim of the web app's tokens with the RepositoryId of the session's repository (the Server resolves the
    // service of each request from it; a session is in one repository).
    public const string RepositoryClaimType = "knt_repo";

    static KntConst()
    {
        Roles = new Dictionary<EnumRoles, string>
        {
            { EnumRoles.Guest, "Guest"},
            { EnumRoles.Staff, "Staff"},
            { EnumRoles.ProjectManager, "Project manager"},
            { EnumRoles.Admin, "Admin"}
        };

        Status = new Dictionary<EnumStatus, string>
        {
            { EnumStatus.Resolved, "Resolved"},
            { EnumStatus.AlarmsPending, "Alarms Pending"}
        };

        StringBuilder info = new();
        info.Append(@"Copyright (C) 2021-2026 Armando Fumero ");
        info.Append(Environment.NewLine + Environment.NewLine);
        info.Append(@"This program is free software; you can redistribute it and/or modify ");
        info.Append(@"it under the terms of the GNU General Public License as published by ");
        info.Append(@"the Free Software Foundation; either version 2 of the License, or ");
        info.Append(@"(at your option) any later version. ");
        info.Append(Environment.NewLine + Environment.NewLine);
        info.Append(@"This program is distributed in the hope that it will be useful, ");
        info.Append(@"but WITHOUT ANY WARRANTY; without even the implied warranty of ");
        info.Append(@"MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the ");
        info.Append(@"GNU General Public License for more details. ");
        info.Append(Environment.NewLine + Environment.NewLine);
        info.Append(@"You should have received a copy of the GNU General Public License along ");
        info.Append(@"with this program; if not, write to the Free Software Foundation, Inc., ");
        info.Append(@"51 Franklin Street, Fifth Floor, Boston, MA 02110-1301 USA. ");
        License = info.ToString();
    }
}

#region Enums 

public enum EnumKAttributeDataType
{
    String,
    TextArea,
    Int,
    Double,
    DateTime,
    Bool,
    TabulatedValue,
    TagsValue
}

// Hierarchical: each role includes every permission of the roles below it, so the numeric values define
// the order (compare them with >=, see KntRoles). Persisted by name (User.RoleDefinition), never by value.
public enum EnumRoles
{
    Guest = 1,
    Staff = 2,
    ProjectManager = 3,
    Admin = 4
}

public enum EnumStatus
{
    Resolved,
    AlarmsPending
}

public enum EnumAlarmType
{
    Standard,
    Daily,
    Weekly,
    Monthly,
    Annual,
    InMinutes
}

public enum EnumNotificationType
{        
    PostIt,
    Email,
    AppInfo,
    ExecuteKntScript
}

public enum EnumActionType
{
    UserAlarm,
    NoteAlarm,
    UserMessage,
    NoteMessage,
    ScriptExecution
}

// The unit of the time window of the tasks panel (see TasksWindow).
public enum EnumTasksWindowUnit
{
    Days,
    Weeks,
    Months
}

// The columns of the tasks panel, in the order it shows them (see TaskPanelRules.Classify).
public enum EnumTaskPanelColumn
{
    Resolved,
    InProgress,
    Pending
}


#endregion 
