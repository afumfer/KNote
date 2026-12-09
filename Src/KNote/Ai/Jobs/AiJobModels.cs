using KNote.Model;
using KNote.Service.Core;

namespace KNote.Ai.Jobs;

/// <summary>The model of the AI jobs of the repository (stage 3a, A6, A7; 3b, B18): its recommended LLM among the chat providers of this
/// installation, without falling back on another one (the Admin chose that model for the repository).</summary>
internal static class AiJobModels
{
    /// <summary>The provider of the repository's recommended LLM here, or why there is none.</summary>
    public static async Task<(AiProviderRef Provider, string Reason)> RecommendedLlmAsync(IKntService service,
        Func<IEnumerable<AiProviderRef>> chatProviders)
    {
        var resModels = await service.SystemValues.GetRepositoryAiModelsAsync().ConfigureAwait(false);
        var model = resModels.IsValid ? resModels.Entity?.LlmModel : null;
        if (string.IsNullOrWhiteSpace(model))
            return (null, JobTexts.NoRecommendedLlm);
        var provider = AiProviderSelection.ForRepository((chatProviders() ?? []).Where(p => p.IsChat), model, null);
        return provider == null ? (null, JobTexts.ModelNotHere(model)) : (provider, null);
    }
}
