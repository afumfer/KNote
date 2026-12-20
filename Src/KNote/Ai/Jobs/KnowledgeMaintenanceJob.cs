using System.Collections.Concurrent;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Model.Jobs;
using KNote.Service.Core;
using KNote.Service.Jobs;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using KNote.Ai.Resources;

namespace KNote.Ai.Jobs;

/// <summary>
/// The maintenance of the knowledge base (KNote Atlas, stage 5, K14, K16, K19): the cards written and brought up to date by themselves,
/// in the Ai lane, Idle (it yields to a person and to everything else of its lane), with a lease, periodic, in both apps; off by default,
/// every 30 minutes between 01:00 and 06:00, 3 cards in each run (KnowledgeMaintenance). Each card is one unit: the next one due
/// (NextCardToMaintainAsync: never written, or a source deleted or changed, «People's notes» changed, new notes of its subject; with no
/// source left, archived there without the AI) written again whole by AiKnowledgeWriter through the Staff commands of the maintenance,
/// which check again that the job is on and its lease is here. It does not yield halfway: canceled, the card is not touched and it is
/// taken again in the next run; asked to yield, it stops after the card it is writing. A card that fails is left for the next run,
/// after the others. A card edited by hand is never taken (K7). Before the cards, once a day, the candidates are detected,
/// without the AI (K11). The model is the repository's recommended LLM and only that one (IKntJobServiceCondition: without it, or where it
/// is not configured, the job does not take its lease). What each host gives: its chat providers and how to build a client of one.
/// </summary>
public sealed class KnowledgeMaintenanceJob : IKntJob, IKntJobServiceCondition
{
    private readonly Func<IEnumerable<AiProviderRef>> _chatProviders;
    private readonly Func<AiProviderRef, IChatClient> _chatClients;
    // The cards that failed the last time they were taken here (until the host stops): taken after the others.
    private readonly ConcurrentDictionary<Guid, bool> _failedCards = new();

    public KnowledgeMaintenanceJob(Func<IEnumerable<AiProviderRef>> chatProviders, Func<AiProviderRef, IChatClient> chatClients)
    {
        _chatProviders = chatProviders;
        _chatClients = chatClients;
    }

    public string Kind => KnowledgeMaintenance.JobKind;

    public KntJobTraits Traits => KnowledgeMaintenance.Traits;

    public JobSettingsDto DefaultSettings => KnowledgeMaintenance.Defaults;

    /// <summary>K14: the repository's recommended LLM, configured in this installation.</summary>
    public async Task<string> CannotRunAsync(IKntService service) =>
        (await AiJobModels.RecommendedLlmAsync(service, _chatProviders).ConfigureAwait(false)).Reason;

    public async Task<KntJobOutcome> RunAsync(KntJobContext context)
    {
        var service = context.Service;
        if (service == null)
            return KntJobOutcome.Failed(AiTexts.KnowledgeMaintenanceJob_TheRepositoryIsNoLongerOpen);
        if (await KnowledgeMaintenance.CannotMaintainAsync(service).ConfigureAwait(false) is string reason)
            return KntJobOutcome.NothingToDo(reason);
        var (provider, noModel) = await AiJobModels.RecommendedLlmAsync(service, _chatProviders).ConfigureAwait(false);
        if (provider == null)
            return KntJobOutcome.NothingToDo(noModel);

        var maxItems = Math.Max(1, context.Settings?.MaxItems ?? KnowledgeMaintenance.DefaultMaxItems);
        var take = new KnowledgeMaintenanceTakeDto { Last = _failedCards.Keys.ToList() };
        int written = 0, updated = 0, archived = 0, failed = 0;
        var notes = new List<Guid>();
        var errors = new List<string>();
        var more = false;

        // K11: first, once a day, the candidates (without the AI). A failure never stops the cards.
        var candidates = 0;
        using (var stop = CancellationTokenSource.CreateLinkedTokenSource(context.Cancel, context.Yield))
        {
            try
            {
                var detected = await service.Knowledge.DetectCandidatesAsync(stop.Token).ConfigureAwait(false);
                if (!detected.IsValid)
                    service.Logger?.LogWarning("KNote Atlas: the candidates of the knowledge base could not be detected: {error}", detected.ErrorMessage);
                else if (detected.Entity.Canceled)
                    more = true; // a person waits: started again in the next run
                else if (detected.Entity.Ran)
                {
                    candidates = detected.Entity.New;
                    service.Logger?.LogInformation("KNote Atlas: the candidates of the knowledge base detected: {detection}.", detected.Entity);
                }
            }
            catch (KntServiceException ex)
            {
                service.Logger?.LogWarning(ex, "KNote Atlas: the candidates of the knowledge base could not be detected.");
            }
        }

        while (true)
        {
            if (context.Cancel.IsCancellationRequested)
                return KntJobOutcome.Canceled();
            var next = await service.Knowledge.NextCardToMaintainAsync(take, context.Cancel).ConfigureAwait(false);
            if (context.Cancel.IsCancellationRequested)
                return KntJobOutcome.Canceled();
            if (!next.IsValid)
                return KntJobOutcome.Failed(next.ErrorMessage, written + updated + archived);
            var due = next.Entity;
            if (due == null)
                break;
            // Already taken as many as a run takes, or a person waits: the rest in the next run.
            if (written + updated + archived + failed >= maxItems || context.Yield.IsCancellationRequested)
            {
                more = true;
                break;
            }
            take.Skip.Add(due.Card.NoteId);
            notes.Add(due.Card.NoteId);
            service.Logger?.LogInformation("KNote Atlas: the knowledge base takes «{card}» ({reason}).", due.Card.Name, KnowledgeMaintenanceRules.Reason(due));
            if (due.Reason == EnumKnowledgeDueReason.Archived)
            {
                archived++;
                continue;
            }

            var request = new DocumentProcessRequestDto
            {
                Kind = EnumDocumentProcessKind.KnowledgeCard,
                Language = due.Card.Header?.Language,
                ProviderAlias = provider.Alias,
                KnowledgeCard = new KnowledgeCardRequestDto { NoteId = due.Card.NoteId }
            };
            var name = due.Card.Name;
            var progress = new Progress<DocumentProcessProgressDto>(value =>
            {
                var line = AtlasJobProgress.Of(value);
                context.Report(line.Done, line.Total, $"«{name}» · {line.Text}");
            });
            var result = await AiKnowledgeWriter.WriteAsync(service, _chatClients, provider, request, progress, service.Logger, context.Cancel,
                maintenance: true).ConfigureAwait(false);
            var phase = result.Entity?.Phase;
            if (phase == EnumDocumentProcessPhase.Canceled)
                return KntJobOutcome.Canceled();
            if (phase == EnumDocumentProcessPhase.Completed)
            {
                _failedCards.TryRemove(due.Card.NoteId, out _);
                if (due.Reason == EnumKnowledgeDueReason.NotWritten)
                    written++;
                else
                    updated++;
                continue;
            }
            failed++;
            _failedCards[due.Card.NoteId] = true;
            errors.Add($"«{name}»: {result.Entity?.Message ?? result.ErrorMessage}");
            service.Logger?.LogWarning("KNote Atlas: the knowledge base could not write «{card}»: {error}", name, result.Entity?.Message ?? result.ErrorMessage);
        }

        var items = written + updated + archived;
        if (items + failed == 0)
            return more ? KntJobOutcome.MoreWork(0, KnowledgeCandidateRules.Outcome(candidates))
                : candidates > 0 ? KntJobOutcome.Done(0, KnowledgeCandidateRules.Outcome(candidates))
                : KntJobOutcome.NothingToDo();
        var message = string.Join(" · ", new[] { KnowledgeMaintenanceRules.Outcome(written, updated, archived, failed, candidates) }.Concat(errors));
        if (failed > 0 && items == 0)
            return new KntJobOutcome(EnumJobRunResult.Failed, message, 0, failed, Notes: notes);
        return new KntJobOutcome(more ? EnumJobRunResult.MoreWork : EnumJobRunResult.Done, message, items, failed, Notes: notes);
    }
}
