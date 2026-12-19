using Shouldly;
using Relay.Core.Features.Attachments.Authorization;
using Relay.Core.Features.Attachments.Models;
using Relay.Core.Features.Attachments.Queries.GetPagedAttachments;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Authorization;

/// <summary>
/// The Admin → Attachments list end to end through its authorizer and handler, against SQL Server:
/// a department admin sees their department incl. shared-in tasks and locked tasks, the all-departments view is for
/// super-admins, and the state filter keeps deleted files visible.
/// </summary>
public sealed class AdminAttachmentListTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private AdminAttachmentWorld _w = null!;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        _w = new AdminAttachmentWorld(Fixture);
        await _w.SeedAsync(TestContext.Current.CancellationToken);
    }

    private async Task<(bool Allowed, AdminAttachmentPageDto? Page)> List(Guid caller, bool superAdmin, AttachmentGridFiltersBo filters)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();
        var uow = AdminAttachmentWorld.Uow(ctx);
        var user = AdminAttachmentWorld.Caller(caller, superAdmin);
        var principal = AdminAttachmentWorld.Principal(user);
        var query = new GetPagedAttachmentsQuery(filters);

        var auth = await new GetPagedAttachmentsAuthorizer(principal, AdminAttachmentWorld.DepartmentAuthorization(uow))
            .AuthorizeAsync(query, ct);
        if (!auth.IsAuthorized)
            return (false, null);

        var handler = new GetPagedAttachmentsHandler(uow, AdminAttachmentWorld.Ldap(),
            AdminAttachmentWorld.Authorization(uow), principal);
        return (true, await handler.Handle(query, ct));
    }

    private AttachmentGridFiltersBo Filters(int? department, AttachmentStateFilter state = AttachmentStateFilter.Active) =>
        new() { DepartmentId = department, Year = 2026, Take = 50, State = state };

    [Fact]
    public async Task DepartmentAdmin_SeesOwnDepartment_IncludingSharedInAndLockedTasks()
    {
        var (allowed, page) = await List(_w.AdminA, false, Filters(_w.DepartmentA));

        allowed.ShouldBeTrue();
        page!.Items.Select(i => i.Id).ShouldBe([_w.LockedFile, _w.SharedFile, _w.ActiveFile], "newest first; no other department, no deleted file, no deleted task");
        page.Total.ShouldBe(3);

        var locked = page.Items.Single(i => i.Id == _w.LockedFile);
        locked.AssignmentIsLocked.ShouldBeTrue();
        locked.CanDelete.ShouldBeTrue();

        var shared = page.Items.Single(i => i.Id == _w.SharedFile);
        shared.IsSharedIn.ShouldBeTrue();
        shared.PrimaryDepartmentId.ShouldBe(_w.DepartmentB);
        shared.PrimaryDepartmentCode.ShouldBe(3266);
        shared.CanDelete.ShouldBeFalse("delete stays with the primary department's admins (D4)");
        shared.CanRestore.ShouldBeFalse();

        page.Items.Single(i => i.Id == _w.ActiveFile).IsSharedIn.ShouldBeFalse();
        page.Items.Single(i => i.Id == _w.ActiveFile).SizeBytes.ShouldBe(3000);
    }

    [Fact]
    public async Task DepartmentAdmin_AskingForAnotherDepartment_IsRefused()
    {
        (await List(_w.AdminA, false, Filters(_w.DepartmentB))).Allowed.ShouldBeFalse();
    }

    [Fact]
    public async Task PlainMember_IsRefused()
        => (await List(_w.Member, false, Filters(_w.DepartmentA))).Allowed.ShouldBeFalse();

    [Fact]
    public async Task DepartmentAdmin_AskingForAllDepartments_IsRefused()
        => (await List(_w.AdminA, false, Filters(null))).Allowed.ShouldBeFalse();

    [Fact]
    public async Task SuperAdmin_WithoutDepartment_SeesAllDepartments_AndMayRestoreDeleted()
    {
        var (allowed, page) = await List(_w.SuperAdmin, true, Filters(null, AttachmentStateFilter.All));

        allowed.ShouldBeTrue();
        page!.Items.Select(i => i.Id).ShouldBe(
            [_w.OtherFile, _w.LockedFile, _w.SharedFile, _w.DeletedFile, _w.ActiveFile],
            "all five of 2026, newest first; neither the deleted task's file nor the 2025 one");
        page.Items.Any(i => i.IsSharedIn).ShouldBeFalse("no requested department, so nothing is 'shared in'");

        var deleted = page.Items.Single(i => i.Id == _w.DeletedFile);
        deleted.IsHidden.ShouldBeTrue();
        deleted.CanRestore.ShouldBeTrue();
        deleted.CanDelete.ShouldBeFalse();
        page.Items.Single(i => i.Id == _w.ActiveFile).CanDelete.ShouldBeTrue();
        page.Items.Single(i => i.Id == _w.ActiveFile).CanRestore.ShouldBeFalse();
    }

    [Fact]
    public async Task DepartmentAdmin_NeverGetsCanRestore()
    {
        var (_, page) = await List(_w.AdminA, false, Filters(_w.DepartmentA, AttachmentStateFilter.All));

        page!.Items.Single(i => i.Id == _w.DeletedFile).CanRestore.ShouldBeFalse("restoring is for super-admins (D3)");
    }

    [Fact]
    public async Task StateFilter_SplitsActiveAndDeleted()
    {
        var (_, deleted) = await List(_w.AdminA, false, Filters(_w.DepartmentA, AttachmentStateFilter.Deleted));
        deleted!.Items.Select(i => i.Id).ShouldBe([_w.DeletedFile]);

        var (_, all) = await List(_w.AdminA, false, Filters(_w.DepartmentA, AttachmentStateFilter.All));
        all!.Total.ShouldBe(4);
    }

    [Fact]
    public async Task Year_And_Paging_AreApplied()
    {
        var (_, old) = await List(_w.AdminA, false, new AttachmentGridFiltersBo { DepartmentId = _w.DepartmentA, Year = 2025, Take = 50 });
        old!.Items.Select(i => i.Id).ShouldBe([_w.OldYearFile]);
        old.Items.Single().SizeBytes.ShouldBeNull();

        var (_, second) = await List(_w.AdminA, false, new AttachmentGridFiltersBo { DepartmentId = _w.DepartmentA, Year = 2026, Skip = 2, Take = 2 });
        second!.Total.ShouldBe(3);
        second.Items.Select(i => i.Id).ShouldBe([_w.ActiveFile]);
    }

    [Fact]
    public async Task Sorting_ByNameAndSize()
    {
        var all = Filters(_w.DepartmentA, AttachmentStateFilter.All);

        all.Sort = AttachmentSort.NameAsc;
        (await List(_w.AdminA, false, all)).Page!.Items.Select(i => i.FileName)
            .ShouldBe(["a-deleted.docx", "b-active.pdf", "locked.txt", "shared.xlsx"]);

        all.Sort = AttachmentSort.SizeDesc;
        (await List(_w.AdminA, false, all)).Page!.Items.Select(i => i.FileName)
            .ShouldBe(["b-active.pdf", "shared.xlsx", "a-deleted.docx", "locked.txt"]);

        all.Sort = AttachmentSort.DateInsertedAsc;
        (await List(_w.AdminA, false, all)).Page!.Items.Select(i => i.FileName)
            .ShouldBe(["b-active.pdf", "a-deleted.docx", "shared.xlsx", "locked.txt"]);
    }

    [Fact]
    public async Task FileNameFilter_Narrows()
    {
        var f = Filters(_w.DepartmentA);
        f.Name = "SHARED";
        (await List(_w.AdminA, false, f)).Page!.Items.Select(i => i.Id).ShouldBe([_w.SharedFile]);
    }

    [Fact]
    public async Task TaskNameAndCodeFilters_Narrow()
    {
        var byName = Filters(_w.DepartmentA);
        byName.AssignmentName = "task 1000 26 002";
        (await List(_w.AdminA, false, byName)).Page!.Items.Select(i => i.Id).ShouldBe([_w.LockedFile]);

        var byCode = Filters(_w.DepartmentA);
        byCode.AssignmentCode = "3266";
        (await List(_w.AdminA, false, byCode)).Page!.Items.Select(i => i.Id).ShouldBe([_w.SharedFile]);
    }
}
