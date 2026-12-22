using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using KNote.Client.AppStoreService.ClientDataServices.Base;
using KNote.Model;
using KNote.Model.Dto;
using Microsoft.AspNetCore.Components.WebAssembly.Http;
using KNote.Client.Resources;

namespace KNote.Client.AppStoreService.ClientDataServices;

public class AiAssistantWebApiService : BaseService, IAiAssistantWebApiService
{
    private static string ChatAction => WebTexts.AiAssistantWebApi_AIAssistant;

    public AiAssistantWebApiService(AppState appState, HttpClient httpClient) : base(appState, httpClient)
    {

    }

    public Task<Result<List<AiActionDto>>> RunActionsAsync(List<AiActionDto> actions, CancellationToken cancellationToken = default) =>
        SendAsync<List<AiActionDto>>(ct => _httpClient.PostAsJsonAsync("api/aiassistant/actions", actions, ct), WebTexts.AiAssistantWebApi_RunTheActionsOfTheAI,
            cancellationToken: cancellationToken);

    public Task<Result<AiModelCapabilitiesDto>> GetCapabilitiesAsync(string providerAlias, CancellationToken cancellationToken = default) =>
        SendAsync<AiModelCapabilitiesDto>(ct => _httpClient.GetAsync($"api/aiassistant/providers/{Uri.EscapeDataString(providerAlias)}/capabilities", ct),
            WebTexts.AiAssistantWebApi_GetWhatTheAIModelCan, notifyErrors: false, cancellationToken: cancellationToken);

    public Task<Result<AiAssistantGuideDto>> GetGuideAsync(string? providerAlias, bool notifyErrors, CancellationToken cancellationToken = default) =>
        SendAsync<AiAssistantGuideDto>(ct => _httpClient.GetAsync($"api/aiassistant/guide?provider={Uri.EscapeDataString(providerAlias ?? "")}", ct),
            WebTexts.AiAssistantWebApi_GetWhatTheAssistantCanDo, notifyErrors: notifyErrors, cancellationToken: cancellationToken);

    public Task<Result<AiChatAttachmentDto>> AddAttachmentAsync(AiChatAttachmentUploadDto attachment, CancellationToken cancellationToken = default) =>
        SendAsync<AiChatAttachmentDto>(ct => _httpClient.PostAsJsonAsync("api/aiassistant/sessions/attachments", attachment, ct), WebTexts.AiAssistantWebApi_AttachTheFile,
            cancellationToken: cancellationToken);

    public Task<Result<AiChatAttachmentContentDto>> GetAttachmentPreviewAsync(Guid sessionNoteId, Guid resourceId, CancellationToken cancellationToken = default) =>
        SendAsync<AiChatAttachmentContentDto>(ct => _httpClient.GetAsync($"api/aiassistant/sessions/{sessionNoteId}/attachments/{resourceId}/preview", ct),
            WebTexts.AiAssistantWebApi_GetTheImageOfTheConversation, notifyErrors: false, cancellationToken: cancellationToken);

    public Task<Result<List<AiProviderInfoDto>>> GetProvidersAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<AiProviderInfoDto>>(ct => _httpClient.GetAsync("api/aiassistant/providers", ct), WebTexts.AiAssistantWebApi_GetAIProviders,
            cancellationToken: cancellationToken);

    // api/aiassistant/chat answers with server-sent events: an "event:" and a "data:" line (AiChatStreamEventDto
    // as JSON) per event, and a blank line after each one. The server not reached, or the answer cut (no network),
    // ends it with an Error event as the server's own; cancelled (cancellationToken), OperationCanceledException.
    public async IAsyncEnumerable<AiChatStreamEventDto> ChatAsync(AiChatRequestDto request,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "api/aiassistant/chat")
        {
            Content = JsonContent.Create(request)
        };
        // Read the answer as it arrives, not once it is complete.
        httpRequest.SetBrowserResponseStreamingEnabled(true);

        var (response, sendError) = await SendChatAsync(httpRequest, cancellationToken);
        if (response == null)
        {
            yield return ErrorEvent(sendError!);
            yield break;
        }

        using var httpRes = response;
        if (!httpRes.IsSuccessStatusCode)
        {
            var res = await ProcessResultFromHttpResponse<AiChatTurnDto>(httpRes, ChatAction, cancellationToken: cancellationToken);
            yield return new AiChatStreamEventDto { Type = AiChatStreamEventTypes.Error, Text = res.ErrorMessage };
            yield break;
        }

        using var stream = await httpRes.Content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(stream);
        var data = new StringBuilder();

        while (true)
        {
            var (line, readError) = await ReadLineAsync(reader, cancellationToken);
            if (readError != null)
            {
                yield return ErrorEvent(readError);
                yield break;
            }
            if (line == null)
                break;

            if (line.StartsWith("data:"))
            {
                if (data.Length > 0)
                    data.Append('\n');
                data.Append(line.AsSpan(line.Length > 5 && line[5] == ' ' ? 6 : 5));
            }
            else if (line.Length == 0 && data.Length > 0)
            {
                var e = ReadEvent(data.ToString());
                data.Clear();
                if (e != null)
                    yield return e;
            }
        }

        if (data.Length > 0 && ReadEvent(data.ToString()) is { } last)
            yield return last;
    }

    public Task<Result<List<AiChatSessionInfoDto>>> GetSessionsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<AiChatSessionInfoDto>>(ct => _httpClient.GetAsync("api/aiassistant/sessions", ct), WebTexts.AiAssistantWebApi_GetAISessions,
            cancellationToken: cancellationToken);

    public Task<Result<List<Guid>>> FindSessionsAsync(string text, CancellationToken cancellationToken = default) =>
        SendAsync<List<Guid>>(ct => _httpClient.GetAsync($"api/aiassistant/sessions/find?text={Uri.EscapeDataString(text)}", ct), WebTexts.AiAssistantWebApi_FindAISessions,
            notifyErrors: false, cancellationToken: cancellationToken);

    public Task<Result<AiChatSessionDto>> GetSessionAsync(Guid noteId, CancellationToken cancellationToken = default) =>
        SendAsync<AiChatSessionDto>(ct => _httpClient.GetAsync($"api/aiassistant/sessions/{noteId}", ct), WebTexts.AiAssistantWebApi_GetAISession,
            cancellationToken: cancellationToken);

    public Task<Result<AiChatSessionDto>> SaveSessionAsync(AiChatSessionDto session, CancellationToken cancellationToken = default) =>
        SendAsync<AiChatSessionDto>(ct => _httpClient.PostAsJsonAsync("api/aiassistant/sessions", session, ct), WebTexts.AiAssistantWebApi_SaveAISession,
            cancellationToken: cancellationToken);

    // An iterator can't yield from a catch: these return the failure, and ChatAsync turns it into an Error event.
    private async Task<(HttpResponseMessage? Response, string? Error)> SendChatAsync(HttpRequestMessage httpRequest,
        CancellationToken cancellationToken)
    {
        try
        {
            return (await _httpClient.SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken), null);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return (null, string.Format(WebTexts.Base_ErrorTheWebServerCouldNot, ex.Message));
        }
    }

    private static async Task<(string? Line, string? Error)> ReadLineAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        try
        {
            return (await reader.ReadLineAsync(cancellationToken), null);
        }
        catch (Exception ex) when ((ex is HttpRequestException or IOException) && !cancellationToken.IsCancellationRequested)
        {
            return (null, string.Format(WebTexts.AiAssistantWebApi_ErrorTheAnswerWasInterrupted, ex.Message));
        }
    }

    private AiChatStreamEventDto ErrorEvent(string error)
    {
        _appState.NotifyError(ChatAction, error);
        return new AiChatStreamEventDto { Type = AiChatStreamEventTypes.Error, Text = error };
    }

    private AiChatStreamEventDto? ReadEvent(string json)
    {
        var e = JsonSerializer.Deserialize<AiChatStreamEventDto>(json, JsonSerializerOptions.Web);
        if (e?.Type == AiChatStreamEventTypes.Error)
            _appState.NotifyError(ChatAction, e.Text ?? "");
        return e;
    }
}
