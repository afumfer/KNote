using KNote.ClientWin.Tests.Fakes;
using KNote.Model;
using KNote.Model.Core;
using KNote.Model.Dto;
using KNote.Reports;

namespace KNote.ClientWin.Tests;

/// <summary>«Repository hygiene» (KNote Atlas, stage 6): the report, the same in both apps.</summary>
[TestClass]
public class HygieneReportTests
{
    private static HygieneNoteDto Note(int number, string topic) => new()
    {
        NoteId = Guid.NewGuid(), NoteNumber = number, Topic = topic, FolderPath = @"Home\Magazines", ModificationDateTime = new DateTime(2026, 3, 14), Characters = 12
    };

    private static string Body(HygieneReportDto hygiene) => HygieneReport.Build(hygiene, "My notes", n => $"notes/number/{n}", DateTime.Now).BodyHtml;

    [TestMethod]
    public void Build_HasTheWholeLists_WithLinksToTheNotes_Encoded()
    {
        var body = Body(new HygieneReportDto
        {
            SuggestionsOn = true, SuggestionsComplete = true, FilesChecked = true, FilesCount = 9,
            Duplicates = [new HygienePairDto { Note = Note(1, "<b>One</b>"), OtherNote = Note(2, "Two"), Similarity = 0.97 }], DuplicatesCount = 1,
            ForgottenNotes = Enumerable.Range(100, 45).Select(n => Note(n, "Short")).ToList(), ForgottenNotesCount = 45,
            Folders = [new HygieneFolderDto { Path = @"Home\Empty" }, new HygieneFolderDto { Path = @"Home\One", Notes = 1, Note = Note(3, "Alone") },
                new HygieneFolderDto { Path = @"Home\System", Notes = 1 }], FoldersCount = 3,
            MissingFiles = [new HygieneFileDto { Name = "a & b.pdf", Note = Note(4, "With a file") }], MissingFilesCount = 1
        });

        StringAssert.Contains(body, "<a href=\"notes/number/1\">#1</a> &lt;b&gt;One&lt;/b&gt;");
        StringAssert.Contains(body, "<a href=\"notes/number/144\">#144</a>", "more than the assistant gives");
        StringAssert.Contains(body, "<a href=\"notes/number/3\">#3</a> Alone");
        StringAssert.Contains(body, "A note of the system");
        StringAssert.Contains(body, "a &amp; b.pdf");
        Assert.IsFalse(body.Contains("knt-notice") || body.Contains("Nothing found."));
    }

    [TestMethod]
    public void Build_SaysWhatIsMissing_AndDoesNotSayThatNoFileIsLost_IfItCouldNotLook()
    {
        var body = Body(new HygieneReportDto { FilesCount = 9 });

        Assert.AreEqual(3, body.Split("Nothing found.").Length - 1, "not for the files");
        StringAssert.Contains(body, "«Suggested relations»".Replace("«", "&#171;").Replace("»", "&#187;"));
        StringAssert.Contains(body, "could not be checked");
    }

    [TestMethod]
    public async Task CreateAsync_AsksForTheWholeLists_AndGivesTheErrors()
    {
        var service = new FakeKntService();
        int? asked = null;
        service.NotesFake.GetHygieneReportAsyncImpl = max =>
        {
            asked = max;
            return Task.FromResult(new Result<HygieneReportDto>(new HygieneReportDto()));
        };
        var created = await HygieneReport.CreateAsync(service, "My notes", NoteCitationLinker.DesktopUrl, DateTime.Now);
        Assert.AreEqual(int.MaxValue, asked);
        Assert.AreEqual("My notes", created.Entity.Heading);

        var failed = new Result<HygieneReportDto> { NotAuthorized = true };
        failed.AddErrorMessage("boom");
        service.NotesFake.GetHygieneReportAsyncImpl = _ => Task.FromResult(failed);
        var error = await HygieneReport.CreateAsync(service, "My notes", NoteCitationLinker.DesktopUrl, DateTime.Now);
        Assert.IsFalse(error.IsValid);
        Assert.IsTrue(error.NotAuthorized);
        StringAssert.Contains(error.ErrorMessage, "boom");
    }
}
