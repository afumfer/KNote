using KNote.Model;
using KNote.Model.Dto;
using KNote.Service.Interfaces;

namespace KNote.ClientWin.Tests.Fakes;

/// <summary>IKntSavedFilterService test double: the filters in a list, with the delegates to change what it answers.</summary>
internal class FakeKntSavedFilterService : IKntSavedFilterService
{
    public List<SavedNotesFilterDto> Filters { get; } = new();
    public Func<Task<Result<List<SavedNotesFilterDto>>>>? GetAllAsyncImpl { get; set; }
    public Func<SavedNotesFilterDto, Task<Result<SavedNotesFilterDto>>>? SaveAsyncImpl { get; set; }

    public Task<Result<List<SavedNotesFilterDto>>> GetAllAsync() =>
        GetAllAsyncImpl?.Invoke() ?? Task.FromResult(new Result<List<SavedNotesFilterDto>>(Filters.OrderBy(f => f.Name).ToList()));

    public Task<Result<SavedNotesFilterDto>> SaveAsync(SavedNotesFilterDto filter)
    {
        if (SaveAsyncImpl != null)
            return SaveAsyncImpl(filter);
        var old = Filters.FirstOrDefault(f => f.NoteId == filter.NoteId);
        var saved = new SavedNotesFilterDto
        {
            NoteId = old?.NoteId ?? Guid.NewGuid(), Name = filter.Name, Filter = filter.Filter ?? old!.Filter, FolderName = old?.FolderName
        };
        Filters.RemoveAll(f => f.NoteId == saved.NoteId);
        Filters.Add(saved);
        return Task.FromResult(new Result<SavedNotesFilterDto>(saved));
    }

    public Task<Result> DeleteAsync(Guid noteId)
    {
        Filters.RemoveAll(f => f.NoteId == noteId);
        return Task.FromResult(new Result());
    }
}
