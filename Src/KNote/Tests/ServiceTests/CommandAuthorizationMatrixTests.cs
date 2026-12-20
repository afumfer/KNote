using System.Reflection;
using KNote.Model;
using KNote.Service.Core;

namespace KNote.Tests.ServiceTests;

/// <summary>
/// The role every Service command requires, as declared with [KntAuthorize]/[KntAllowAnonymous] on its
/// class, compared both ways against the agreed authorization matrix below. A new command without an
/// attribute, a command whose role changes, or a command removed from the code makes this fail - change
/// the matrix only together with a deliberate change of the security design.
/// </summary>
[TestClass]
public class CommandAuthorizationMatrixTests
{
    private const string Anonymous = "Anonymous";

    private static readonly Dictionary<string, string> ExpectedMatrix = BuildExpectedMatrix();

    private static Dictionary<string, string> BuildExpectedMatrix()
    {
        var matrix = new Dictionary<string, string>();

        void Add(string role, params string[] commands)
        {
            foreach (var command in commands)
                matrix.Add(command, role);
        }

        Add(Anonymous,
            "KntUsersAuthenticateAsyncCommand", "KntUsersRegisterAsyncCommand",
            "KntUsersCreatePasswordResetAsyncCommand", "KntUsersResetPasswordAsyncCommand",
            "KntSystemValueGetRepositoryInfoAsyncCommand");

        // Reading anything in the repository.
        Add(nameof(EnumRoles.Guest),
            "KntFoldersGetAllAsyncCommand", "KntFoldersGetAsyncCommand", "KntFoldersGetByNumAsyncCommand",
            "KntFoldersGetTreeAsyncCommand", "KntFoldersGetHomeAsyncCommand", "KntFoldersGetHomeChildrenAsyncCommand",
            "KntKAttributesGetAllAsyncCommand", "KntKAttributesGetAllByTypeAsyncCommand", "KntKAttributesGetAsyncCommand",
            "KntKAttributesTabulatedValuesAsyncCommand",
            "KntNotesGetAllAsyncCommand", "KntNotesGetMinimalAllAsyncCommand", "KntNotesHomeAllAsyncCommand", "KntNotesHomeFolderAsyncCommand",
            "KntNotesGetAsyncCommand", "KntNotesGetByNumberAsyncCommand", "KntNotesGetCitedNoteAsyncCommand", "KntNotesGetExtendedAsyncCommand",
            "KntNotesGetByFolderAsyncCommand", "KntNotesGetMinimalByFolderAsyncCommand", "KntNotesGetFilterAsyncCommand",
            "KntNotesGetMinimalFilterAsyncCommand", "KntNotesGetSearchAsyncCommand", "KntNotesGetMinimalSearchAsyncCommand",
            "KntNotesGetResourcesAsyncCommand", "KntNotesGetResourcesInfoAsyncCommand", "KntNotesGetResourceAsyncCommand",
            "KntNotesGetNoteTasksAsyncCommand", "KntNotesGetTasksPanelAsyncCommand", "KntNotesGetNoteTaskAsyncCommand",
            "KntNotesGetMessagesAsyncCommand", "KntNotesGetMessageAsyncCommand", "KntNotesGetAlarmsCalendarAsyncCommand",
            "KntNotesGetTraceNotesFromAsyncCommand", "KntNotesGetTraceNotesToAsyncCommand",
            "KntNotesGetWindowAsyncCommand", "KntNotesGetVisibleNotesIdAsyncCommand",
            "KntNoteTypeGetAllAsyncCommand", "KntNoteTypeGetAsyncCommand",
            "KntSystemValueGetAllAsyncCommand", "KntSystemValueGetByScopeKeyAsyncCommand", "KntSystemValueGetAsyncCommand",
            // KNote Atlas: the repository's AI models (every installation must use its embedding model).
            "KntSystemValueGetRepositoryAiModelsAsyncCommand",
            // KNote Atlas: the state of the semantic index, bringing it up to date before a search (derived data) and the
            // search by meaning.
            "KntSemanticSearchGetIndexStatusAsyncCommand", "KntSemanticSearchRefreshPendingAsyncCommand",
            "KntSemanticSearchSearchAsyncCommand", "KntSemanticSearchGetSimilarNotesAsyncCommand",
            // KNote Atlas, stage 3a (A8): who maintains the index (the notices of the searches).
            "KntSemanticSearchGetIndexMaintainerAsyncCommand",
            // KNote Atlas, stage 4: what «Process pending resources» would process (counts, no content).
            "KntResourceContentGetProcessingStatusAsyncCommand",
            // KNote Atlas, stage 4: the text read of a document (the same notes the user sees).
            "KntResourceContentGetDocumentTextAsyncCommand", "KntResourceContentGetPhotoFileAsyncCommand",
            "KntResourceContentGetDocumentToReadAsyncCommand", "KntResourceContentDrawDocumentPageAsyncCommand",
            "KntResourceContentGetNoteDocumentsAsyncCommand",
            // KNote Atlas, stage 2: the pace of the models in the summaries (for the estimates).
            "KntSummaryGetStateAsyncCommand", "KntSummaryGetDocumentTranslationsAsyncCommand",
            // KNote Atlas, stage 2 (2.2): the noise policy and how many notes it leaves out (no content).
            "KntSummaryGetNoisePolicyAsyncCommand", "KntSummaryCountNoiseAsyncCommand",
            // KNote Atlas: the windows of the context of the AI (profile, glossary, task instructions).
            "KntAtlasContextGetProfileInfoAsyncCommand", "KntAtlasContextGetGlossaryInfoAsyncCommand",
            "KntAtlasContextFindGlossaryTermsAsyncCommand",
            "KntAtlasContextGetTaskPromptsAsyncCommand",
            // The history of a note and its versions (H.3): reading it, as reading the note.
            "KntHistoryGetNoteHistoryAsyncCommand", "KntHistoryGetNoteVersionAsyncCommand",
            "KntHistoryGetNoteComparisonAsyncCommand",
            // The retention of the history (H25): reading it.
            "KntHistoryGetRetentionAsyncCommand",
            // The background jobs: their settings and how each one is (the panel «Background jobs» is for everyone).
            "KntJobsGetSettingsAsyncCommand", "KntJobsGetStatesAsyncCommand",
            // «Repository changes» (H28): the notes for any user; the structure, checked inside (H29).
            "KntHistoryGetRepositoryChangesAsyncCommand", "KntHistoryGetRepositoryChangesUsersAsyncCommand",
            "KntTraceNoteTypeGetAllAsyncCommand", "KntTraceNoteTypeGetAsyncCommand",
            "KntUsersGetAllAsyncCommand", "KntUsersGetAsyncCommand", "KntUsersGetByUserNameAsyncCommand",
            // The user's own account (every user has one).
            "KntUsersGetProfileAsyncCommand", "KntUsersSaveProfileAsyncCommand", "KntUsersChangePasswordAsyncCommand");

        // Creating, editing and deleting notes and everything inside them. KntNotesGetAlarmNotesIdAsyncCommand
        // is here too: besides reading the due alarms it updates them (alarm processing).
        // KNote Atlas, stage 3a (A4): the maintenance of the index, only with the job on and its lease in this installation.
        Add(nameof(EnumRoles.Staff), "KntSemanticSearchMaintainIndexAsyncCommand");
        // KNote Atlas, stage 3a (A4): the maintenance of the photos and the documents (only with the job on and its lease here).
        Add(nameof(EnumRoles.Staff), "KntResourceContentPrepareMaintenanceAsyncCommand", "KntResourceContentSaveMaintenanceRunAsyncCommand");
        // KNote Atlas, stage 3b (B6): the suggested relations (only with the job on and its lease here).
        Add(nameof(EnumRoles.Staff), "KntRelationsMaintainAsyncCommand");
        // KNote Atlas, stage 3b (B17): the job of the scheduled summaries takes one and keeps how it ended (only with the job on and its lease here).
        Add(nameof(EnumRoles.Staff), "KntSummaryTakeScheduledSummaryAsyncCommand", "KntSummarySaveScheduledSummaryRunAsyncCommand");
        Add(nameof(EnumRoles.Staff), "KntRelationsConfirmAsyncCommand");
        Add(nameof(EnumRoles.Staff), "KntRelationsDismissAsyncCommand");
        // KNote Atlas, stage 6 (L10): what could be tidied up, for the assistant.
        Add(nameof(EnumRoles.Staff), "KntNotesGetHygieneReportAsyncCommand");
        Add(nameof(EnumRoles.Guest), "KntRelationsGetSuggestedAsyncCommand");
        Add(nameof(EnumRoles.Guest), "KntRelationsGetGraphAsyncCommand");

        Add(nameof(EnumRoles.Staff),
            "KntFoldersUpdateOrderNotesAsyncCommand",
            "KntNotesNewAsyncCommand", "KntNotesNewExtendedAsyncCommand", "KntNotesSaveAsyncCommand",
            "KntNotesSaveExtendedAsyncCommand", "KntNotesDeleteAsyncCommand", "KntNotesDeleteExtendedAsyncCommand",
            "KntNotesSaveResourceAsyncCommand", "KntNotesSaveResourceInfoAsyncCommand", "KntNotesUploadResourceAsyncCommand", "KntNotesDeleteResourceAsyncCommand",
            "KntNotesDeleteResourceInfoAsyncCommand", "KntNotesSaveNoteTaskAsyncCommand", "KntNotesDeleteNoteTaskAsyncCommand",
            "KntNotesNewMessageAsyncCommand", "KntNotesSaveMessageAsyncCommand", "KntNotesDeleteMessageAsyncCommand", "KntNotesSaveTraceNoteAsyncCommand",
            "KntNotesDeleteTraceNoteAsyncCommand", "KntNotesSaveWindowAsyncCommand", "KntNotesGetAlarmNotesIdAsyncCommand",
            "KntNotesConsumeDueAlarmsAsyncCommand", "KntNotesGetAlarmNoticesAsyncCommand",
            "KntNotesPatchFolderAsyncCommand", "KntNotesPatchChangeTagsAsyncCommand",
            // Restoring a version of a note (H23): it saves the note; recovering a deleted one (H24), who deletes notes.
            "KntHistoryRestoreNoteVersionAsyncCommand",
            "KntHistoryGetDeletedNotesAsyncCommand", "KntHistoryRecoverNoteAsyncCommand");

        // The AI assistant's sessions: notes and tasks of the user's own (Staff, like the assistant), also to
        // read them, since the assistant itself requires Staff.
        Add(nameof(EnumRoles.Staff),
            "KntAiSessionsGetUserSessionsAsyncCommand", "KntAiSessionsGetAsyncCommand", "KntAiSessionsSaveAsyncCommand",
            "KntAiSessionsAddAttachmentAsyncCommand", "KntAiSessionsGetAttachmentAsyncCommand", "KntAiSessionsFindAsyncCommand");

        // The chat room threads: public to every Staff user (the chat room requires Staff), who reads them, creates
        // them, joins them and writes in them (notes, tasks and the resources of its images).
        Add(nameof(EnumRoles.Staff),
            "KntChatRoomsGetThreadsAsyncCommand", "KntChatRoomsGetAsyncCommand", "KntChatRoomsCreateAsyncCommand",
            "KntChatRoomsGetGeneralAsyncCommand", "KntChatRoomsJoinAsyncCommand", "KntChatRoomsAddMessageAsyncCommand",
            "KntChatRoomsAddImageAsyncCommand", "KntChatRoomsFindThreadsAsyncCommand");

        // The saved filters of the notes: reading them, as filtering the notes; saving them, as any note.
        Add(nameof(EnumRoles.Guest), "KntSavedFiltersGetAllAsyncCommand");
        Add(nameof(EnumRoles.Staff), "KntSavedFiltersSaveAsyncCommand", "KntSavedFiltersDeleteAsyncCommand");

        // KNote Atlas: what the AI receives, put together for the assistant (Staff, like the assistant).
        Add(nameof(EnumRoles.Staff), "KntAtlasContextComposeAsyncCommand");

        // KNote Atlas, stage 4: describing a photo of a note with the AI (who edits the note's resources).
        Add(nameof(EnumRoles.Staff),
            "KntResourceContentGetPhotoContextAsyncCommand", "KntResourceContentSaveAiDescriptionAsyncCommand",
            // ... and reading a document now.
            "KntResourceContentReadDocumentAsyncCommand", "KntResourceContentGetDocumentContextAsyncCommand",
            "KntResourceContentGetScannedDocumentsAsyncCommand", "KntResourceContentGetPageContextAsyncCommand",
            "KntResourceContentSaveTranscriptionAsyncCommand");

        // KNote Atlas, stage 2: summarizing or translating a long document of a note in a new note (who edits the notes).
        Add(nameof(EnumRoles.Staff),
            "KntSummaryPrepareDocumentAsyncCommand", "KntSummarySaveDocumentSummaryAsyncCommand",
            "KntSummarySaveDocumentTranslationAsyncCommand");
        // The selection of a summary and the corrections of «Review selection» (2.3, chapter 8: who asks for summaries and corrects).
        Add(nameof(EnumRoles.Staff),
            "KntSummaryPrepareSelectionAsyncCommand", "KntSummarySaveRelevanceCorrectionsAsyncCommand",
            "KntSummaryGetNotesToClassifyAsyncCommand", "KntSummarySaveRelevanceAiAnswersAsyncCommand",
            "KntSummaryPreparePeriodAsyncCommand", "KntSummarySavePeriodSummaryAsyncCommand");
        // KNote Atlas, stage 5 (K32): an extraction of knowledge, as a summary (who asks for summaries).
        Add(nameof(EnumRoles.Staff),
            "KntSummaryPrepareExtractionAsyncCommand", "KntSummarySaveExtractionAsyncCommand",
            "KntSummaryGetSavedExtractionsAsyncCommand");

        Add(nameof(EnumRoles.ProjectManager),
            "KntFoldersSaveAsyncCommand", "KntFoldersDeleteAsyncCommand",
            // KNote Atlas: the search evaluation (it measures the repository's search).
            "KntSemanticSearchGetSearchEvaluationAsyncCommand", "KntSemanticSearchEvaluateQueryAsyncCommand",
            "KntSemanticSearchSaveSearchEvaluationReportAsyncCommand",
            // KNote Atlas: creating the notes of the context of the AI (who saves them, too).
            "KntAtlasContextCreateProfileAsyncCommand", "KntAtlasContextFillProfileFoldersAndTypesAsyncCommand",
            "KntAtlasContextCreateGlossaryAsyncCommand", "KntAtlasContextCustomizeTaskAsyncCommand",
            // ... and deciding the terms proposed for the glossary (stage 5, K23).
            "KntAtlasContextAcceptGlossaryProposalAsyncCommand", "KntAtlasContextDismissGlossaryProposalAsyncCommand",
            // KNote Atlas, stage 2 (2.2, D3): keeping the noise policy (the person responsible).
            "KntSummarySaveNoisePolicyAsyncCommand",
            // KNote Atlas, stage 3b (B16, B20): the scheduled summaries (the person in charge: they carry email addresses).
            "KntSummaryGetScheduledSummariesAsyncCommand", "KntSummarySaveScheduledSummariesAsyncCommand",
            "KntSummaryRunScheduledSummaryNowAsyncCommand",
            // KNote Atlas, stage 5 (5.3a, K1, K15, K36): the knowledge base, its cards and its settings (the person responsible).
            "KntKnowledgeSaveSettingsAsyncCommand", "KntKnowledgeCreateCardAsyncCommand", "KntKnowledgePrepareCardAsyncCommand",
            "KntKnowledgeSaveCardAsyncCommand", "KntKnowledgeMarkContradictionReviewedAsyncCommand", "KntKnowledgeArchiveCardAsyncCommand",
            "KntKnowledgeReactivateCardAsyncCommand", "KntKnowledgeKeepCardAsyncCommand", "KntKnowledgeKeepEditedCardAsyncCommand",
            "KntKnowledgeAcceptCandidateAsyncCommand", "KntKnowledgeDismissCandidateAsyncCommand",
            "KntKnowledgeAddNotesToCardAsyncCommand");

        // KNote Atlas, stage 5 (5.3b.1, K14): the maintenance of the knowledge base, as the other jobs of KNote Atlas (only with the job on
        // and its lease here).
        Add(nameof(EnumRoles.Staff),
            "KntKnowledgeNextCardToMaintainAsyncCommand", "KntKnowledgePrepareCardToMaintainAsyncCommand",
            "KntKnowledgeSaveCardFromMaintenanceAsyncCommand", "KntKnowledgeDetectCandidatesAsyncCommand");

        // KNote Atlas, stage 5 (5.5a, K13): proposing a card, as making an extraction.
        Add(nameof(EnumRoles.Staff), "KntKnowledgeProposeCardAsyncCommand");

        // KNote Atlas, stage 5 (5.3a): reading the knowledge base, as any note.
        Add(nameof(EnumRoles.Guest), "KntKnowledgeGetSettingsAsyncCommand", "KntKnowledgeGetCardsAsyncCommand",
            "KntKnowledgeGetCardsToReviewAsyncCommand", "KntKnowledgeGetBaseAsyncCommand", "KntKnowledgeGetCandidatesAsyncCommand", "KntKnowledgeGetCardSourcesAsyncCommand",
            "KntAtlasContextGetGlossaryProposalsAsyncCommand");

        // Repository administration.
        Add(nameof(EnumRoles.Admin),
            "KntKAttributesSaveAsyncCommand", "KntKAttributesDeleteAsyncCommand",
            "KntNoteTypeSaveAsyncCommand", "KntNoteTypeAddSystemTypeAsyncCommand", "KntTraceNoteTypeAddSystemTypeAsyncCommand", "KntNoteTypeDeleteAsyncCommand",
            "KntSystemValueSaveAsyncCommand", "KntSystemValueDeleteAsyncCommand", "KntSystemValueSaveRepositoryNameAsyncCommand",
            "KntSystemValueSaveRepositoryAiModelsAsyncCommand", "KntSystemValueSaveCitationMarkAsyncCommand",
            "KntSemanticSearchRunIndexAsyncCommand", "KntSemanticSearchDeleteModelIndexAsyncCommand",
            // KNote Atlas, stage 4: «Process pending resources» (as the semantic index).
            "KntResourceContentPrepareProcessingAsyncCommand", "KntResourceContentSaveProcessingRunAsyncCommand",
            "KntTraceNoteTypeSaveAsyncCommand", "KntTraceNoteTypeDeleteAsyncCommand",
            "KntUsersSaveAsyncCommand", "KntUsersDeleteAsyncCommand", "KntUsersCreateAsyncCommand",
            "KntUsersSetPasswordAsyncCommand", "KntUsersGetPasswordStampAsyncCommand");

        // The alarms of every user (the Server's alarms services, which run without a user).
        Add(nameof(EnumRoles.Admin),
            "KntNotesConsumeAllUsersDueAlarmsAsyncCommand");

        // The history (H25, H27): its retention and removing a deleted note for good.
        Add(nameof(EnumRoles.Admin),
            "KntHistorySaveRetentionAsyncCommand", "KntHistoryRemoveDeletedNoteAsyncCommand");

        // The settings of the background jobs of the repository (J11).
        Add(nameof(EnumRoles.Admin), "KntJobsSaveSettingsAsyncCommand");

        return matrix;
    }

    private static List<Type> CommandTypes() =>
        typeof(KntService).Assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && IsCommand(t))
            .ToList();

    private static bool IsCommand(Type type)
    {
        for (var t = type.BaseType; t != null; t = t.BaseType)
        {
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(KntCommandServiceBase<>))
                return true;
        }
        return false;
    }

    private static string? DeclaredRole(Type commandType)
    {
        var anonymous = commandType.GetCustomAttribute<KntAllowAnonymousAttribute>(inherit: false);
        var authorize = commandType.GetCustomAttribute<KntAuthorizeAttribute>(inherit: false);

        if (anonymous != null && authorize != null)
            return "both [KntAllowAnonymous] and [KntAuthorize]";
        if (anonymous != null)
            return Anonymous;
        return authorize?.MinimumRole.ToString();
    }

    [TestMethod]
    public void EveryCommand_DeclaresExactlyOneAuthorizationAttribute()
    {
        var undeclared = CommandTypes()
            .Where(t => DeclaredRole(t) is null or "both [KntAllowAnonymous] and [KntAuthorize]")
            .Select(t => t.Name)
            .ToList();

        Assert.AreEqual(0, undeclared.Count, "Commands without a single authorization attribute: " + string.Join(", ", undeclared));
    }

    [TestMethod]
    public void DeclaredRoles_MatchTheAuthorizationMatrix()
    {
        var declared = CommandTypes().ToDictionary(t => t.Name, DeclaredRole);

        var differences = new List<string>();
        foreach (var (command, role) in declared)
        {
            if (!ExpectedMatrix.TryGetValue(command, out var expected))
                differences.Add($"{command}: declares {role}, missing from the matrix");
            else if (expected != role)
                differences.Add($"{command}: declares {role}, the matrix says {expected}");
        }
        foreach (var command in ExpectedMatrix.Keys.Except(declared.Keys))
            differences.Add($"{command}: in the matrix, but no such command in KNote.Service");

        Assert.AreEqual(0, differences.Count, string.Join(Environment.NewLine, differences));
    }

    [TestMethod]
    public void Commands_UseTheRepositoryScope()
    {
        var applicationScoped = CommandTypes()
            .Where(t => t.GetCustomAttribute<KntAuthorizeAttribute>(inherit: false)?.Scope == AuthorizationScope.Application)
            .Select(t => t.Name)
            .ToList();

        Assert.AreEqual(0, applicationScoped.Count,
            "A command always acts on one repository: " + string.Join(", ", applicationScoped));
    }
}
