using Microsoft.EntityFrameworkCore.Storage;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Commands.ChangeAssignmentSharing;
using Relay.Core.Features.Assignments.Contracts.Commands.ChangeAssignmentSharing;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Auditing;

namespace Relay.Unit.Domain;

public sealed class ChangeAssignmentSharingHandlerTests
{
    private const int PrimaryDepartmentId = 5;
    private const int OtherDepartmentId = 8;

    private static (ChangeAssignmentSharingHandler Sut, Assignment Assignment) Build()
    {
        var assignment = Assignment.Create(
            Guid.NewGuid(), "T", "", 2026, 1, null, null, default, default, 0, default);
        assignment.Id = 5;
        assignment.SetPrimaryDepartment(PrimaryDepartmentId);

        var repo = Substitute.For<IAssignmentRepository>();
        repo.GetByIdWithIncludesAsync(assignment.Id).Returns(assignment);

        var departments = Substitute.For<IDepartmentsRepository>();
        departments.GetByIdAsync(OtherDepartmentId).Returns(new Core.Domain.Entities.Department { Id = OtherDepartmentId, Code = 8, DepartmentName = "Eight", Abbreviation = "E" });
        departments.GetByIdAsync(PrimaryDepartmentId).Returns(new Core.Domain.Entities.Department { Id = PrimaryDepartmentId, Code = 5, DepartmentName = "Five", Abbreviation = "F" });

        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.Returns(repo);
        uow.DepartmentRepository.Returns(departments);
        uow.BeginTransactionAsync(Arg.Any<CancellationToken>()).Returns(Substitute.For<IDbContextTransaction>());

        var currentUser = Substitute.For<ICurrentUserAccessor>();
        var auditContext = Substitute.For<IAuditContext>();

        return (new ChangeAssignmentSharingHandler(uow, currentUser, auditContext), assignment);
    }

    private static ChangeAssignmentSharingCommand Cmd(int departmentId, SharingAction action) =>
        new(new ChangeAssignmentSharingRequest { AssignmentId = 5, DepartmentId = departmentId, Action = action, RowVersion = [1] },
            Guid.NewGuid().ToString());

    [Fact]
    public async Task Share_AddsCoOwner_AndReturnsResultingDepartmentIds()
    {
        var (sut, assignment) = Build();

        var response = await sut.Handle(Cmd(OtherDepartmentId, SharingAction.Share), CancellationToken.None);

        assignment.AssignmentDepartments.Select(u => u.DepartmentId).OrderBy(x => x).ShouldBe([PrimaryDepartmentId, OtherDepartmentId]);
        response.DepartmentIds.OrderBy(x => x).ShouldBe([PrimaryDepartmentId, OtherDepartmentId]);
    }

    [Fact]
    public async Task Unshare_PrimaryDepartment_Throws()
    {
        var (sut, _) = Build();

        await Should.ThrowAsync<CannotUnsharePrimaryDepartmentException>(
            () => sut.Handle(Cmd(PrimaryDepartmentId, SharingAction.Unshare), CancellationToken.None));
    }
}
