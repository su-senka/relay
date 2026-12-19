using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Relay.Core.Common;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Departments.Authorization;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;

namespace Relay.Integration.Infrastructure;

/// <summary>
/// Admin → Attachments fixture: two departments, a task shared from B into A, a locked and a
/// soft-deleted task, active and deleted attachments. Seeded once per test through <see cref="SeedAsync"/>.
/// </summary>
public sealed class AdminAttachmentWorld(DatabaseFixture fixture)
{
    public readonly Guid Creator = Guid.NewGuid();
    public readonly Guid AdminA = Guid.NewGuid();
    public readonly Guid AdminB = Guid.NewGuid();
    public readonly Guid SuperAdmin = Guid.NewGuid();
    public readonly Guid Member = Guid.NewGuid();

    public int DepartmentA, DepartmentB;
    public int PlainTask, SharedTask, LockedTask, OtherTask, DeletedTask, OldYearTask;
    public int ActiveFile, DeletedFile, SharedFile, LockedFile, OtherFile, DeletedTaskFile, OldYearFile;

    public async Task SeedAsync(CancellationToken ct)
    {
        await using var ctx = fixture.CreateContext();
        var adminA = new Person { GUID = AdminA };
        var adminB = new Person { GUID = AdminB };
        ctx.People.AddRange(new Person { GUID = Creator }, new Person { GUID = Member }, adminA, adminB);
        var departmentA = new Department { Code = 1000, DepartmentName = "Department A", Abbreviation = "A", Admins = [adminA] };
        var departmentB = new Department { Code = 3266, DepartmentName = "Department B", Abbreviation = "B", Admins = [adminB] };
        ctx.Departments.AddRange(departmentA, departmentB);
        await ctx.SaveChangesAsync(ct);
        (DepartmentA, DepartmentB) = (departmentA.Id, departmentB.Id);

        var plain = Task(departmentA, "/1/", "1000 26 001", 2026);
        var shared = Task(departmentB, "/2/", "3266 26 001", 2026);
        shared.AddDepartment(departmentA.Id);
        var locked = Task(departmentA, "/3/", "1000 26 002", 2026);
        locked.Lock(Creator, new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc));
        var other = Task(departmentB, "/4/", "3266 26 002", 2026);
        var deleted = Task(departmentA, "/5/", "1000 26 003", 2026);
        var oldYear = Task(departmentA, "/6/", "1000 25 001", 2025);
        ctx.Assignments.AddRange(plain, shared, locked, other, deleted, oldYear);
        await ctx.SaveChangesAsync(ct);
        deleted.SoftDelete(DateTime.UtcNow);
        await ctx.SaveChangesAsync(ct);
        (PlainTask, SharedTask, LockedTask, OtherTask, DeletedTask, OldYearTask) =
            (plain.Id, shared.Id, locked.Id, other.Id, deleted.Id, oldYear.Id);

        var day = new DateTime(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc);
        var files = new[]
        {
            File(plain.Id, "b-active.pdf", day, false, 3000),
            File(plain.Id, "a-deleted.docx", day.AddDays(1), true, 1000),
            File(shared.Id, "shared.xlsx", day.AddDays(2), false, 2000),
            File(locked.Id, "locked.txt", day.AddDays(3), false, 10),
            File(other.Id, "other.txt", day.AddDays(4), false, 20),
            File(deleted.Id, "of-deleted-task.txt", day.AddDays(5), false, 30),
            File(oldYear.Id, "old.txt", day.AddDays(6), false, null),
        };
        ctx.Attachments.AddRange(files);
        await ctx.SaveChangesAsync(ct);
        (ActiveFile, DeletedFile, SharedFile, LockedFile, OtherFile, DeletedTaskFile, OldYearFile) =
            (files[0].Id, files[1].Id, files[2].Id, files[3].Id, files[4].Id, files[5].Id, files[6].Id);
    }

    private Attachment File(int assignmentId, string name, DateTime inserted, bool hidden, long? size) => new()
    {
        AssignmentId = assignmentId, AuthorGuid = Creator, Name = name, ContentType = "application/octet-stream",
        FilePath = $"{assignmentId}/{name}", DateInserted = inserted, IsHidden = hidden,
        DateDeleted = hidden ? inserted.AddHours(1) : null, SizeBytes = size,
    };

    private Assignment Task(Department primary, string path, string code, int year)
    {
        var task = Assignment.Create(
            createdByGuid: Creator, name: "Task " + code, description: string.Empty, year: year, level: 1,
            parentId: null, categoryId: null, dateStarted: new DateTime(year, 1, 1),
            dateOfExpectedCompletion: new DateTime(year, 12, 31), percentFinished: 0,
            dateCreated: new DateTime(year, 1, 1));
        task.AssignHierarchyPath(HierarchyId.Parse(path));
        task.AssignCode(code);
        task.SetPrimaryDepartment(primary.Id);
        return task;
    }

    public static ClaimsPrincipal Caller(Guid guid, bool superAdmin = false)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, guid.ToString("D")) };
        if (superAdmin)
            claims.Add(new Claim(ClaimTypes.Role, "SuperAdministrator"));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }

    public static ICurrentUserPrincipal Principal(ClaimsPrincipal user)
    {
        var p = Substitute.For<ICurrentUserPrincipal>();
        p.Principal.Returns(user);
        return p;
    }

    public static IPeopleDirectory Ldap()
    {
        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(Arg.Any<Guid>()).Returns(c => new DirectoryPerson
        {
            Guid = c.Arg<Guid>().ToString(), DisplayName = "Author", Username = "author", Email = "author@example.com"
        });
        return directory;
    }

    /// <summary>A unit of work over real repositories (the attachments one included) on one context.</summary>
    public static UnitOfWork Uow(RelayContext ctx, IAttachmentsRepository? attachments = null)
        => new(ctx,
            new AssignmentRepository(ctx),
            attachments ?? new AttachmentsRepository(ctx),
            Substitute.For<ICategoriesRepository>(),
            new SectionsRepository(ctx),
            Substitute.For<ICommentsRepo>(),
            Substitute.For<IPositionsRepository>(),
            new PeopleRepository(ctx, NullLogger<PeopleRepository>.Instance),
            Substitute.For<IReservationsRepository>(),
            new TagRepository(ctx),
            new DepartmentsRepository(ctx),
            Substitute.For<INotificationSettingsRepository>(),
            Substitute.For<INotificationRepository>(),
            Substitute.For<IProfilePhotoRepository>());

    public static AssignmentAuthorizationService Authorization(IUnitOfWork uow) => new(uow);

    public static DepartmentAuthorizationService DepartmentAuthorization(IUnitOfWork uow) => new(uow);
}
