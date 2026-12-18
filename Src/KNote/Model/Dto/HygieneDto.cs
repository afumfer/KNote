using System;
using System.Collections.Generic;

namespace KNote.Model.Dto;

/// <summary>
/// What could be tidied up in a repository (KNote Atlas, stage 6, L10-L12), for the assistant and for the report «Repository
/// hygiene»: each list with its first items (as many as asked for) and how many there are in all.
/// </summary>
public class HygieneReportDto
{
    public List<HygienePairDto> Duplicates { get; set; } = new();
    public int DuplicatesCount { get; set; }
    public List<HygieneNoteDto> ForgottenNotes { get; set; } = new();
    public int ForgottenNotesCount { get; set; }
    public List<HygieneFolderDto> Folders { get; set; } = new();
    public int FoldersCount { get; set; }

    // The resources kept in files whose file is not in the resources folder, and how many are kept in files.
    public List<HygieneFileDto> MissingFiles { get; set; } = new();
    public int MissingFilesCount { get; set; }
    public int FilesCount { get; set; }
    // The resources folder could be read: if not, nothing is said to be missing.
    public bool FilesChecked { get; set; }

    // Where the duplicates come from: the similar notes kept by the job «Suggested relations».
    public bool SuggestionsOn { get; set; }
    // The job went through all the notes with the semantic index.
    public bool SuggestionsComplete { get; set; }
}

public class HygieneNoteDto
{
    public Guid NoteId { get; set; }
    public int NoteNumber { get; set; }
    public string Topic { get; set; }
    public Guid FolderId { get; set; }
    public string FolderPath { get; set; }
    public DateTime ModificationDateTime { get; set; }
    // The characters of its text as it is read.
    public int Characters { get; set; }
}

public class HygienePairDto
{
    public HygieneNoteDto Note { get; set; }
    public HygieneNoteDto OtherNote { get; set; }
    public double Similarity { get; set; }
}

public class HygieneFileDto
{
    public Guid ResourceId { get; set; }
    // The name of the file, without the prefix it is kept with.
    public string Name { get; set; }
    public HygieneNoteDto Note { get; set; }
}

public class HygieneFolderDto
{
    public Guid FolderId { get; set; }
    public int FolderNumber { get; set; }
    public string Name { get; set; }
    public string Path { get; set; }
    public int Notes { get; set; }
    // Its only note; null in an empty folder, or if it is one of the system's.
    public HygieneNoteDto Note { get; set; }
}
