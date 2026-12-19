using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Core;

namespace KNote.Tests.Helpers;

/// <summary>A note type of the system, created as a setup of a test: the service only lets KNote create them (see SystemTypes).</summary>
internal static class SystemTypeExtensions
{
    public static Task<Result<NoteTypeDto>> AddSystemNoteTypeAsync(this IKntService service, string name) =>
        service.Repository.NoteTypes.AddAsync(new NoteTypeDto { NoteTypeId = Guid.NewGuid(), Name = name });
}
