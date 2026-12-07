using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Jobs;
using Microsoft.Extensions.AI;

namespace KNote.Ai.Jobs;

/// <summary>
/// The maintenance of the photos and the documents (KNote Atlas, stage 3a, A1, A2, A6): «Process pending resources» by itself, in the
/// Ai lane, Idle (it yields to a person and to everything else of its lane), with a lease, periodic, in both apps; off by default, every
/// 30 minutes between 01:00 and 06:00, 20 resources in each run (ResourcesMaintenance). Each run is the batch of stage 4
/// (AiResourceProcessor: photos, documents to read, scanned pages and short summaries; never the descriptions written by people) through
/// the Staff commands of the maintenance, which check again that the job is on and its lease is here. The model is the repository's
/// recommended LLM and only that one (IKntJobServiceCondition: without it, or where it is not configured, the job does not take its
/// lease); if it doesn't see images, only the documents with text. When it did something, the host brings the index up to date
/// (indexAfter: the update of always or, with the maintenance of the index, its nudge). What each host gives: its chat providers and
/// how to build a client of one.
/// </summary>
public sealed class ResourcesMaintenanceJob : IKntJob, IKntJobServiceCondition
{
    private readonly Func<IEnumerable<AiProviderRef>> _chatProviders;
    private readonly Func<AiProviderRef, IChatClient> _chatClients;
    private readonly Action<IKntService> _indexAfter;
    private readonly Func<AiProviderRef, CancellationToken, Task<bool>> _supportsImages;

    public ResourcesMaintenanceJob(Func<IEnumerable<AiProviderRef>> chatProviders, Func<AiProviderRef, IChatClient> chatClients,
        Action<IKntService> indexAfter = null, Func<AiProviderRef, CancellationToken, Task<bool>> supportsImages = null)
    {
        _chatProviders = chatProviders;
        _chatClients = chatClients;
        _indexAfter = indexAfter;
        _supportsImages = supportsImages ?? AiModelCapabilities.SupportsImagesAsync;
    }

    public string Kind => ResourcesMaintenance.JobKind;

    public KntJobTraits Traits => ResourcesMaintenance.Traits;

    public JobSettingsDto DefaultSettings => ResourcesMaintenance.Defaults;

    /// <summary>A5, A6: the repository's recommended LLM, configured in this installation.</summary>
    public async Task<string> CannotRunAsync(IKntService service) => (await ModelAsync(service).ConfigureAwait(false)).Reason;

    public async Task<KntJobOutcome> RunAsync(KntJobContext context)
    {
        var service = context.Service;
        if (service == null)
            return KntJobOutcome.Failed("The repository is no longer open here.");
        if (await ResourcesMaintenance.CannotMaintainAsync(service).ConfigureAwait(false) is string reason)
            return KntJobOutcome.NothingToDo(reason);
        var (provider, noModel) = await ModelAsync(service).ConfigureAwait(false);
        if (provider == null)
            return KntJobOutcome.NothingToDo(noModel);

        // A6: the photos and the scanned pages need a model that sees images; without it, the documents with text.
        var seesImages = await _supportsImages(provider, context.Cancel).ConfigureAwait(false);
        var options = new ResourceProcessingOptionsDto
        {
            Photos = seesImages,
            Documents = true,
            ScannedPages = seesImages,
            OcrPages = true,
            PersonDescriptions = EnumPersonDescriptions.Skip
        };
        var maxItems = context.Settings?.MaxItems ?? ResourcesMaintenance.DefaultMaxItems;

        // Yield: stop after the resource it is doing (as at its limit), keeping what is done, and return MoreWork.
        var result = await AiResourceProcessor.ProcessAsync(service, _chatClients(provider), provider, options, new Progress(context),
            service.Logger, context.Cancel, maxItems, maintenance: true, yield: context.Yield).ConfigureAwait(false);

        var progress = result.Entity;
        if (!result.IsValid && progress == null)
            return KntJobOutcome.Failed(result.ListErrorMessage.FirstOrDefault() ?? "The photos and the documents could not be processed.");
        var items = progress.PhotosDescribed + progress.DocumentsRead + progress.PagesTranscribed + progress.DocumentsSummarized;
        if (progress.Phase == EnumResourceProcessingPhase.Completed && items == 0 && progress.ErrorsCount == 0 && !progress.LimitReached)
            return KntJobOutcome.NothingToDo();

        if (items > 0 && _indexAfter != null && await HasIndexAsync(service).ConfigureAwait(false))
            _indexAfter(service);

        var outcome = KntAtlasOutcomes.Of(progress);
        if (!seesImages && outcome.Result != EnumJobRunResult.Failed)
            outcome = outcome with { Message = string.Join(" · ", new[] { outcome.Message, JobTexts.NoImages(provider.Model) }.Where(m => !string.IsNullOrEmpty(m))) };
        if (outcome.Result == EnumJobRunResult.Done && progress.LimitReached)
            return outcome with { Result = EnumJobRunResult.MoreWork };
        return outcome;
    }

    // The repository's recommended LLM among the chat providers of this installation, without falling back on another one (A6, A7: the
    // Admin chose that model for the repository): the provider, or why there is none.
    private async Task<(AiProviderRef Provider, string Reason)> ModelAsync(IKntService service)
    {
        var resModels = await service.SystemValues.GetRepositoryAiModelsAsync().ConfigureAwait(false);
        var model = resModels.IsValid ? resModels.Entity?.LlmModel : null;
        if (string.IsNullOrWhiteSpace(model))
            return (null, JobTexts.NoRecommendedLlm);
        var provider = AiProviderSelection.ForRepository((_chatProviders() ?? []).Where(p => p.IsChat), model, null);
        return provider == null ? (null, JobTexts.ModelNotHere(model)) : (provider, null);
    }

    private static async Task<bool> HasIndexAsync(IKntService service)
    {
        var index = await service.SemanticSearch.GetIndexStatusAsync().ConfigureAwait(false);
        return index.IsValid && index.Entity?.Status != EnumSemanticIndexStatus.None;
    }

    // The progress of the batch to the engine (the column «Progress» of the panel), in the same thread.
    private sealed class Progress : IProgress<ResourceProcessingProgressDto>
    {
        private readonly KntJobContext _context;

        public Progress(KntJobContext context) => _context = context;

        public void Report(ResourceProcessingProgressDto value)
        {
            if (value == null)
                return;
            var line = AtlasJobProgress.Of(value);
            _context.Report(line.Done, line.Total, line.Text);
        }
    }
}
