using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Authorization;

/// <summary>
/// Admin → Attachments: an admin of any department a task is shared with may open its attachment
/// files, and may do nothing else with the task. Real repositories against SQL Server.
/// </summary>
public sealed class AttachmentAdminScopeTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _creator = Guid.NewGuid();
    private readonly Guid _primaryAdmin = Guid.NewGuid();
    private readonly Guid _sharedAdmin = Guid.NewGuid();
    private readonly Guid _unrelatedAdmin = Guid.NewGuid();
    private readonly Guid _sharedMember = Guid.NewGuid();

    private int _task;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var primaryAdmin = new Person { GUID = _primaryAdmin };
        var sharedAdmin = new Person { GUID = _sharedAdmin };
        var unrelatedAdmin = new Person { GUID = _unrelatedAdmin };
        ctx.People.AddRange(new Person { GUID = _creator }, new Person { GUID = _sharedMember },
            primaryAdmin, sharedAdmin, unrelatedAdmin);
        var primary = new Department { Code = 1000, DepartmentName = "Primary", Abbreviation = "P", Admins = [primaryAdmin] };
        var shared = new Department { Code = 3266, DepartmentName = "Shared", Abbreviation = "S", Admins = [sharedAdmin] };
        var other = new Department { Code = 3277, DepartmentName = "Other", Abbreviation = "C", Admins = [unrelatedAdmin] };
        ctx.Departments.AddRange(primary, shared, other);
        await ctx.SaveChangesAsync(ct);

        var task = Assignment.Create(
            createdByGuid: _creator, name: "Task", description: string.Empty, year: 2026, level: 1,
            parentId: null, categoryId: null, dateStarted: new DateTime(2026, 1, 1),
            dateOfExpectedCompletion: new DateTime(2026, 12, 31), percentFinished: 0,
            dateCreated: new DateTime(2026, 1, 1));
        task.AssignHierarchyPath(HierarchyId.Parse("/1/"));
        task.AssignCode("1000 26 001");
        task.SetPrimaryDepartment(primary.Id);
        task.AddDepartment(shared.Id);
        ctx.Assignments.Add(task);
        await ctx.SaveChangesAsync(ct);
        _task = task.Id;
    }

    [Fact]
    public async Task AdminOfASharedDepartment_OpensFiles_ButNothingElseWidens()
    {
        await using var ctx = CreateContext();
        var sut = Sut(ctx);
        var caller = Caller(_sharedAdmin);

        (await sut.CanOpenAttachmentFilesAsync(_task, caller)).ShouldBeTrue();
        (await sut.CanReadAttachmentsAsync(_task, caller)).ShouldBeFalse("comments, the task detail flag and history stay as they were");
        (await sut.CanWriteAttachmentsAsync(_task, caller)).ShouldBeFalse("deleting stays with the primary department");
    }

    [Fact]
    public async Task AdminOfThePrimaryDepartment_StillOpensAndWrites()
    {
        await using var ctx = CreateContext();
        var sut = Sut(ctx);

        (await sut.CanOpenAttachmentFilesAsync(_task, Caller(_primaryAdmin))).ShouldBeTrue();
        (await sut.CanWriteAttachmentsAsync(_task, Caller(_primaryAdmin))).ShouldBeTrue();
    }

    [Fact]
    public async Task AdminOfAnUnrelatedDepartment_CannotOpenFiles()
    {
        await using var ctx = CreateContext();
        (await Sut(ctx).CanOpenAttachmentFilesAsync(_task, Caller(_unrelatedAdmin))).ShouldBeFalse();
    }

    [Fact]
    public async Task PlainPersonWithoutInvolvement_CannotOpenFiles()
    {
        await using var ctx = CreateContext();
        (await Sut(ctx).CanOpenAttachmentFilesAsync(_task, Caller(_sharedMember))).ShouldBeFalse();
    }

    private static AssignmentAuthorizationService Sut(RelayContext ctx)
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.DepartmentRepository.Returns(new DepartmentsRepository(ctx));
        uow.AssignmentRepository.Returns(new AssignmentRepository(ctx));
        uow.PeopleRepository.Returns(new PeopleRepository(ctx, NullLogger<PeopleRepository>.Instance));
        return new AssignmentAuthorizationService(uow);
    }

    private static ClaimsPrincipal Caller(Guid guid) =>
        new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, guid.ToString("D"))], authenticationType: "Test"));
}
