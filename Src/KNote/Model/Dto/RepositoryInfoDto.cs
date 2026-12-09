using System;

namespace KNote.Model.Dto;

// What identifies a repository, read from its own database (SystemValues DB_REPOSITORYID and
// DB_REPOSITORYNAME): the Guid given to the database once, and the name the users see; and how its notes are cited
// (NOTE_CITATION_MARK).
public class RepositoryInfoDto
{
    public Guid RepositoryId { get; set; }
    public string Name { get; set; }
    // The mark of the citations of its notes (NOTE_CITATION_MARK, NoteCitationLinker): "#" unless it says another one.
    public string CitationMark { get; set; } = NoteCitationLinker.DefaultMark;
}
