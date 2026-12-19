using KNote.ClientWin.Controllers;
using KNote.ClientWin.Core;
using KNote.ClientWin.Tests.Fakes;
using KNote.Model;
using KNote.Model.Dto;

namespace KNote.ClientWin.Tests;

/// <summary>
/// The types a person can choose for a relation in TraceNoteEditorCtrl (KNote Atlas, stage 3b, B1): never the types of KNote (@DerivedFrom,
/// @Mentions, @Similar, @Dismissed), but the one of the relation edited stays; @IncludeCode, also of the system, is offered at the end.
/// </summary>
[TestClass]
public class TraceNoteEditorCtrlTests
{
    private static readonly TraceNoteTypeDto DerivedFrom = new() { TraceNoteTypeId = Guid.NewGuid(), Name = KntConst.DerivedFromTraceNoteType };

    private static (TraceNoteEditorCtrl Ctrl, FakeKntService Service) CreateCtrl()
    {
        var ctrl = new TraceNoteEditorCtrl(new Store(new TestFactoryViews()) { AppUserName = "jdoe" });
        var service = new FakeKntService();
        var types = new List<TraceNoteTypeDto>
        {
            new() { TraceNoteTypeId = Guid.NewGuid(), Name = "Blocks" }, DerivedFrom,
            new() { TraceNoteTypeId = Guid.NewGuid(), Name = KntConst.MentionsTraceNoteType },
            new() { TraceNoteTypeId = Guid.NewGuid(), Name = KntConst.SimilarTraceNoteType },
            new() { TraceNoteTypeId = Guid.NewGuid(), Name = KntConst.DismissedTraceNoteType },
            new() { TraceNoteTypeId = Guid.NewGuid(), Name = "@IncludeCode" }
        };
        service.TraceNoteTypesFake.GetAllAsyncImpl = () => Task.FromResult(new Result<List<TraceNoteTypeDto>>(types));
        return (ctrl, service);
    }

    [TestMethod]
    public async Task ANewRelation_OffersOnlyTheTypesOfThePeople()
    {
        var (ctrl, service) = CreateCtrl();
        await ctrl.NewModel(service);

        await ctrl.LoadTraceNoteTypeOptionsAsync();

        CollectionAssert.AreEqual(new[] { "Blocks", "@IncludeCode" }, ctrl.TraceNoteTypeOptions.Select(t => t.Name).ToArray());
    }

    [TestMethod]
    public async Task ARelationOfATypeOfKNote_KeepsItsType()
    {
        var (ctrl, service) = CreateCtrl();
        ctrl.LoadModel(service, new TraceNoteDto { TraceNoteId = Guid.NewGuid(), TraceNoteTypeId = DerivedFrom.TraceNoteTypeId }, false);

        await ctrl.LoadTraceNoteTypeOptionsAsync();

        CollectionAssert.AreEqual(new[] { "Blocks", KntConst.DerivedFromTraceNoteType, "@IncludeCode" },
            ctrl.TraceNoteTypeOptions.Select(t => t.Name).ToArray());
    }
}
