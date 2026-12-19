using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Service.Interfaces;

public interface IKntTraceNoteTypeService
{
    Task<Result<List<TraceNoteTypeDto>>> GetAllAsync();
    Task<Result<TraceNoteTypeDto>> GetAsync(Guid id);
    Task<Result<TraceNoteTypeDto>> SaveAsync(TraceNoteTypeDto entity);
    Task<Result<TraceNoteTypeDto>> DeleteAsync(Guid id);
    /// <summary>Adds to the repository a relation type of the system that people use in their own notes (SystemTypes, ForPeople).</summary>
    Task<Result<TraceNoteTypeDto>> AddSystemTypeAsync(string name);
}
