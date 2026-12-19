using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using KNote.Model;
using KNote.Model.Dto;

namespace KNote.Service.Interfaces;

public interface IKntNoteTypeService
{
    Task<Result<List<NoteTypeDto>>> GetAllAsync();
    Task<Result<NoteTypeDto>> GetAsync(Guid id);
    Task<Result<NoteTypeDto>> SaveAsync(NoteTypeDto entity);
    Task<Result<NoteTypeDto>> DeleteAsync(Guid id);
    /// <summary>Adds to the repository a note type of the system that people use in their own notes (SystemTypes, ForPeople).</summary>
    Task<Result<NoteTypeDto>> AddSystemTypeAsync(string name);
}