using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;
using KNote.Service.Interfaces;
using KNote.Service.ServicesCommands;

namespace KNote.Service.Services;

public class KntAiSessionService : KntServiceBase, IKntAiSessionService
{
    #region Constructor

    public KntAiSessionService(IKntService service) : base(service)
    {

    }

    #endregion

    #region IKntAiSessionService

    public async Task<Result<List<AiChatSessionInfoDto>>> GetUserSessionsAsync()
    {
        var command = new KntAiSessionsGetUserSessionsAsyncCommand(Service);
        return await ExecuteCommand(command);
    }

    public async Task<Result<List<Guid>>> FindAsync(string text)
    {
        var command = new KntAiSessionsFindAsyncCommand(Service, text);
        return await ExecuteCommand(command);
    }

    public async Task<Result<AiChatSessionDto>> GetAsync(Guid noteId)
    {
        var command = new KntAiSessionsGetAsyncCommand(Service, noteId);
        return await ExecuteCommand(command);
    }

    public async Task<Result<AiChatSessionDto>> SaveAsync(AiChatSessionDto session)
    {
        var command = new KntAiSessionsSaveAsyncCommand(Service, session);
        return await ExecuteCommand(command);
    }

    public async Task<Result<AiChatAttachmentDto>> AddAttachmentAsync(AiChatAttachmentUploadDto attachment)
    {
        var command = new KntAiSessionsAddAttachmentAsyncCommand(Service, attachment);
        return await ExecuteCommand(command);
    }

    public async Task<Result<AiChatAttachmentContentDto>> GetAttachmentAsync(Guid sessionNoteId, Guid resourceId)
    {
        var command = new KntAiSessionsGetAttachmentAsyncCommand(Service, new AiChatAttachmentDto { SessionNoteId = sessionNoteId, ResourceId = resourceId });
        return await ExecuteCommand(command);
    }

    #endregion
}
