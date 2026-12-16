using KNote.ClientWin.Controllers;
using KNote.ClientWin.Views;
using KNote.Model;
using KNote.Model.Dto;

namespace KNote.ClientWin.Core;

public class FactoryViewsWinForms : IFactoryViews
{
    public ViewFactoryRegistry Registry { get; } = new();

    public FactoryViewsWinForms()
    {
        Registry.Register<MonitorCtrl, IViewBase>(c => new MonitorForm(c));
        Registry.Register<KntScriptConsoleCtrl, IViewBase>(c => new KntScriptConsoleForm(c));
        Registry.Register<FoldersSelectorCtrl, IViewSelector<FolderWithServiceRef>>(c => new FoldersSelectorForm(c));
        Registry.Register<NotesSelectorCtrl, IViewNotesSelector>(c => new NotesSelectorForm(c));
        Registry.Register<KNoteManagementCtrl, IViewKNoteManagement>(c => new KNoteManagementForm(c));
        Registry.Register<NoteEditorCtrl, IViewNoteEditorEmbeddable<NoteExtendedDto>>(c => new NoteEditorForm(c));
        Registry.Register<PostItEditorCtrl, IViewPostItEditor<NoteDto>>(c => new PostItEditorForm(c));
        Registry.Register<PostItPropertiesCtrl, IViewPostIt<WindowDto>>(c => new PostItPropertiesForm(c));
        Registry.Register<FolderEditorCtrl, IViewEditor<FolderDto>>(c => new FolderEditorForm(c));
        Registry.Register<RepositoryEditorCtrl, IViewEditor<RepositoryRef>>(c => new RepositoryEditorForm(c));
        Registry.Register<UserRegisterCtrl, IViewEditor<UserRegisterDto>>(c => new UserRegisterForm(c));
        Registry.Register<UserProfileCtrl, IViewEditor<UserProfileDto>>(c => new UserProfileForm(c));
        Registry.Register<ChangePasswordCtrl, IViewEditor<ChangePasswordModel>>(c => new ChangePasswordForm(c));
        Registry.Register<LoginCtrl, IViewEditor<LoginModel>>(c => new LoginForm(c));
        Registry.Register<NotesListCsvExportCtrl, IViewFileExport>(c => new FileExportForm());
        Registry.Register<UserEditorCtrl, IViewEditor<UserDto>>(c => new UserEditorForm(c));
        Registry.Register<UsersManageCtrl, IViewManageList<UserDto>>(c => new UsersManageForm(c));
        Registry.Register<KNoteManagementCtrl, IViewBase>(c => new NotifyForm(c), key: "Notify");
        Registry.Register<KNoteManagementCtrl, IViewBase>(c => new KNoteAboutForm(c), key: "About");
        Registry.Register<MessageEditorCtrl, IViewEditor<KMessageDto>>(c => new MessageEditorForm(c));
        Registry.Register<ResourceEditorCtrl, IViewEditor<ResourceDto>>(c => new ResourceEditorForm(c));
        Registry.Register<AttributeEditorCtrl, IViewEditor<KAttributeDto>>(c => new AttributeEditorForm(c));
        Registry.Register<KAttributeTabulatedValueEditorCtrl, IViewEditor<KAttributeTabulatedValueDto>>(c => new KAttributeTabulatedValueEditorForm(c));
        Registry.Register<KAttributesManageCtrl, IViewManageList<KAttributeInfoDto>>(c => new KAttributesManageForm(c));
        Registry.Register<TaskEditorCtrl, IViewEditor<NoteTaskDto>>(c => new TaskEditorForm(c));
        Registry.Register<TraceNoteEditorCtrl, IViewEditor<TraceNoteDto>>(c => new TraceNoteEditorForm(c));
        Registry.Register<NoteTypesSelectorCtrl, IViewEmbeddable>(c => new NoteTypesSelectorForm(c));
        Registry.Register<UsersSelectorCtrl, IViewEmbeddable>(c => new UsersSelectorForm(c));
        Registry.Register<AppInfoAlarmsCtrl, IViewAppInfoAlarms>(c => new AppInfoAlarmsForm(c));
        Registry.Register<NoteTypeEditorCtrl, IViewEditor<NoteTypeDto>>(c => new NoteTypeEditorForm(c));
        Registry.Register<NoteTypesManageCtrl, IViewManageList<NoteTypeDto>>(c => new NoteTypesManageForm(c));
        Registry.Register<TraceNoteTypeEditorCtrl, IViewEditor<TraceNoteTypeDto>>(c => new TraceNoteTypeEditorForm(c));
        Registry.Register<TraceNoteTypesManageCtrl, IViewManageList<TraceNoteTypeDto>>(c => new TraceNoteTypesManageForm(c));
        Registry.Register<NoteAttributeEditorCtrl, IViewEditor<NoteKAttributeDto>>(c => new NoteAttributeEditorForm(c));
        Registry.Register<NotesSearchParamCtrl, IViewEmbeddable>(c => new NotesSearchParamForm(c));
        Registry.Register<NotesFilterParamCtrl, IViewEmbeddable>(c => new NotesFilterParamForm(c));
        Registry.Register<OptionsEditorCtrl, IViewEditor<OptionsModel>>(c => new OptionsEditorForm(c));
        Registry.Register<KNoteAIAssistantCtrl, IViewBase>(c => new KNoteAIAssistantForm(c));
        Registry.Register<AtlasCtrl, IViewAtlas>(c => new AtlasForm(c));
        Registry.Register<LongDocumentSummaryCtrl, IViewLongDocumentSummary>(c => new LongDocumentSummaryForm(c));
        Registry.Register<AiProviderEditorCtrl, IViewEditor<AiProviderRef>>(c => new AiProviderEditorForm(c));
        Registry.Register<RepositoryAiModelsCtrl, IViewEditorEmbeddable<RepositoryAiModelsDto>>(c => new RepositoryAiModelsForm(c));
        Registry.Register<RepositorySemanticIndexCtrl, IViewSemanticIndex>(c => new RepositorySemanticIndexForm(c));
        Registry.Register<RepositoryResourcesCtrl, IViewResourceProcessing>(c => new RepositoryResourcesForm(c));
        Registry.Register<RepositoryNoisePolicyCtrl, IViewNoisePolicy>(c => new RepositoryNoisePolicyForm(c));
        Registry.Register<RepositoryPeriodSummaryCtrl, IViewPeriodSummary>(c => new RepositoryPeriodSummaryForm(c));
        Registry.Register<RepositoryScheduledSummariesCtrl, IViewScheduledSummaries>(c => new RepositoryScheduledSummariesForm(c));
        Registry.Register<ScheduledSummaryEditorCtrl, IViewScheduledSummaryEditor>(c => new ScheduledSummaryEditorForm(c));
        Registry.Register<RepositoryExtractionCtrl, IViewExtraction>(c => new RepositoryExtractionForm(c));
        Registry.Register<RepositoryKnowledgeCtrl, IViewKnowledge>(c => new RepositoryKnowledgeForm(c));
        Registry.Register<ReviewSourcesCtrl, IViewReviewSources>(c => new ReviewSourcesForm(c));
        Registry.Register<ReviewSelectionCtrl, IViewReviewSelection>(c => new ReviewSelectionForm(c));
        Registry.Register<NoteVersionCtrl, IViewNoteVersion>(c => new NoteVersionForm(c));
        Registry.Register<NoteGraphCtrl, IViewNoteGraph>(c => new NoteGraphForm(c));
        Registry.Register<NoteCompareCtrl, IViewNoteCompare>(c => new NoteCompareForm(c));
        Registry.Register<DeletedNotesCtrl, IViewDeletedNotes>(c => new DeletedNotesForm(c));
        Registry.Register<RepositoryChangesCtrl, IViewRepositoryChanges>(c => new RepositoryChangesForm(c));
        Registry.Register<BackgroundJobsCtrl, IViewBackgroundJobs>(c => new BackgroundJobsForm(c));
        Registry.Register<JobSettingsCtrl, IViewJobSettings>(c => new JobSettingsForm(c));
        Registry.Register<AiProvidersManageCtrl, IViewManageList<AiProviderRef>>(c => new AiProvidersManageForm(c));
        Registry.Register<KntChatCtrl, IViewChatRoom>(c => new KntChatForm(c));
        Registry.Register<KntServerCOMCtrl, IViewServerCOM>(c => new KntServerCOMForm(c));
        Registry.Register<KntLabCtrl, IViewBase>(c => new KntLabForm(c));
        Registry.Register<HeavyProcessCtrl, IViewHeavyProcess>(c => new HeavyProcessForm(c));
        Registry.Register<ReportPreviewCtrl, IViewBase>(c => new ReportPreviewForm(c));
    }
}
