using System.Net.Http.Json;
using KNote.Client.AppStoreService.ClientDataServices.Base;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Client.Resources;

namespace KNote.Client.AppStoreService.ClientDataServices;

public class AtlasWebApiService : BaseService, IAtlasWebApiService
{
    public AtlasWebApiService(AppState appState, HttpClient httpClient) : base(appState, httpClient)
    {

    }

    public Task<Result<AtlasProfileInfoDto>> GetProfileAsync(CancellationToken cancellationToken = default) =>
        SendAsync<AtlasProfileInfoDto>(ct => _httpClient.GetAsync("api/atlas/profile", ct), WebTexts.AtlasWebApi_RepositoryProfile, cancellationToken: cancellationToken);

    public Task<Result<NoteDto>> CreateProfileAsync() =>
        SendAsync<NoteDto>(ct => _httpClient.PostAsync("api/atlas/profile", null, ct), WebTexts.AtlasWebApi_CreateTheProfile, true);

    public Task<Result<NoteDto>> FillProfileAsync() =>
        SendAsync<NoteDto>(ct => _httpClient.PostAsync("api/atlas/profile/fill", null, ct), WebTexts.AtlasWebApi_FillInFoldersAndTypes, true);

    public Task<Result<AtlasGlossaryInfoDto>> GetGlossaryAsync(CancellationToken cancellationToken = default) =>
        SendAsync<AtlasGlossaryInfoDto>(ct => _httpClient.GetAsync("api/atlas/glossary", ct), WebTexts.AtlasWebApi_Glossary, cancellationToken: cancellationToken);

    public Task<Result<NoteDto>> CreateGlossaryAsync() =>
        SendAsync<NoteDto>(ct => _httpClient.PostAsync("api/atlas/glossary", null, ct), WebTexts.AtlasWebApi_CreateTheGlossary, true);

    public Task<Result<List<GlossaryProposalDto>>> GetGlossaryProposalsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<GlossaryProposalDto>>(ct => _httpClient.GetAsync("api/atlas/glossary/proposals", ct), WebTexts.AtlasWebApi_ProposedTerms, cancellationToken: cancellationToken);

    public Task<Result<List<GlossaryProposalDto>>> AcceptGlossaryProposalAsync(GlossaryProposalAcceptDto proposal) =>
        SendAsync<List<GlossaryProposalDto>>(ct => _httpClient.PostAsJsonAsync("api/atlas/glossary/proposals/accept", proposal, ct), WebTexts.AtlasWebApi_AcceptTheTerm);

    public Task<Result<List<GlossaryProposalDto>>> DismissGlossaryProposalAsync(string key) =>
        SendAsync<List<GlossaryProposalDto>>(ct => _httpClient.PostAsJsonAsync("api/atlas/glossary/proposals/dismiss", key, ct), WebTexts.AtlasWebApi_DismissTheTerm);

    public Task<Result<List<AtlasTaskPromptStatusDto>>> GetTaskPromptsAsync(CancellationToken cancellationToken = default) =>
        SendAsync<List<AtlasTaskPromptStatusDto>>(ct => _httpClient.GetAsync("api/atlas/tasks", ct), WebTexts.AtlasWebApi_TaskInstructions, cancellationToken: cancellationToken);

    public Task<Result<NoteDto>> CustomizeTaskAsync(string taskKey) =>
        SendAsync<NoteDto>(ct => _httpClient.PostAsync($"api/atlas/tasks/{Uri.EscapeDataString(taskKey)}/customize", null, ct), WebTexts.AtlasWebApi_CustomizeTheTask);

    public Task<Result<AiComposedPromptDto>> ComposeAsync(AiComposeRequestDto request, CancellationToken cancellationToken = default) =>
        SendAsync<AiComposedPromptDto>(ct => _httpClient.PostAsJsonAsync("api/atlas/compose", request, ct), WebTexts.AtlasWebApi_WhatTheAIReceives,
            cancellationToken: cancellationToken);
}
