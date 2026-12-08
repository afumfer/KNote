using System;

namespace KNote.Model.Dto;

/// <summary>
/// The number and topic of a note, read in a light query (IKntNoteRepository.GetNoteTitlesAsync): the notes a background job touched,
/// noted in its row of the history (T45). Its type, to leave out the notes of the system.
/// </summary>
public class NoteTitleDto
{
    public Guid NoteId { get; set; }
    public int NoteNumber { get; set; }
    public string Topic { get; set; }
    public Guid? NoteTypeId { get; set; }
}
