using System.Text;
using FluentValidation;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Features.Assignments.Contracts.Queries.ExportAssignments;
using Relay.Core.Features.Attachments.Models;
using Relay.Core.Features.Attachments.Queries.ExportAttachments;
using Relay.Infra.Excel;
using Relay.Integration.Infrastructure;
using Attachment = Relay.Core.Domain.Entities.Attachment;

namespace Relay.Integration.Authorization;

/// <summary>The Admin → Attachments export: the list's rows and rules, as a file.</summary>
public sealed class ExportAttachmentsTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private AdminAttachmentWorld _w = null!;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        _w = new AdminAttachmentWorld(Fixture);
        await _w.SeedAsync(TestContext.Current.CancellationToken);
    }

    private async Task<(bool Allowed, string? Name, string? Csv)> Export(Guid caller, bool superAdmin, int? departmentId,
        AttachmentStateFilter state = AttachmentStateFilter.All)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();
        var uow = AdminAttachmentWorld.Uow(ctx);
        var query = new ExportAttachmentsQuery(new AttachmentGridFiltersBo { DepartmentId = departmentId, Year = 2026, State = state }, ExportFormat.Csv);

        var auth = await new ExportAttachmentsAuthorizer(
            AdminAttachmentWorld.Principal(AdminAttachmentWorld.Caller(caller, superAdmin)),
            AdminAttachmentWorld.DepartmentAuthorization(uow)).AuthorizeAsync(query, ct);
        if (!auth.IsAuthorized)
            return (false, null, null);

        var result = await new ExportAttachmentsHandler(uow, AdminAttachmentWorld.Ldap(), new ExcelService()).Handle(query, ct);
        using var reader = new StreamReader(result.FileStream, Encoding.UTF8);
        return (true, result.FileDownloadName, await reader.ReadToEndAsync(ct));
    }

    [Fact]
    public async Task DepartmentAdmin_GetsTheirDepartmentsFile()
    {
        var (allowed, name, csv) = await Export(_w.AdminA, false, _w.DepartmentA);

        allowed.ShouldBeTrue();
        name.ShouldBe("attachments_1000_2026.csv");
        csv.ShouldContain("Task number,Task name,Department (primary),Shared,File,Size (B),Uploaded by,Uploaded,Modified,State,Locked");
        csv.ShouldContain("shared.xlsx");
        csv.ShouldContain("Deleted");
        csv.ShouldNotContain("other.txt");
        csv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length.ShouldBe(1 + 4);
    }

    [Fact]
    public async Task DepartmentAdmin_IsRefusedForAnotherDepartment_AndForAllDepartments()
    {
        (await Export(_w.AdminA, false, _w.DepartmentB)).Allowed.ShouldBeFalse();
        (await Export(_w.AdminA, false, null)).Allowed.ShouldBeFalse();
    }

    [Fact]
    public async Task SuperAdmin_ExportsAllDepartments()
    {
        var (allowed, name, csv) = await Export(_w.SuperAdmin, true, null);

        allowed.ShouldBeTrue();
        name.ShouldBe("attachments_all_2026.csv");
        csv.ShouldContain("other.txt");
    }

    [Fact]
    public async Task MoreThanTheCap_IsRefused()
    {
        var attachments = Substitute.For<IAttachmentsRepository>();
        attachments.GetForExportAsync(Arg.Any<AttachmentGridFilters>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Enumerable.Range(0, 10_001).Select(_ => new Attachment { Name = "x", ContentType = "x", FilePath = "x" }).ToList());
        await using var ctx = CreateContext();
        var uow = AdminAttachmentWorld.Uow(ctx, attachments);
        var sut = new ExportAttachmentsHandler(uow, AdminAttachmentWorld.Ldap(), new ExcelService());

        var ex = await Should.ThrowAsync<ValidationException>(() =>
            sut.Handle(new ExportAttachmentsQuery(new AttachmentGridFiltersBo { DepartmentId = _w.DepartmentA, Year = 2026 }), TestContext.Current.CancellationToken));
        ex.Errors.Single().ErrorMessage.ShouldBe("Too many rows, narrow the filter.");
    }
}
