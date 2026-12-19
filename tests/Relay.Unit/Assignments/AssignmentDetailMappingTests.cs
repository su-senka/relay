using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using Relay.Core.Common;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Queries.GetAssignmentDetail;
using DepartmentEntity = Relay.Core.Domain.Entities.Department;

namespace Relay.Unit.Assignments;

/// <summary>What the detail needs for "department: sections" and "Created by … · date".</summary>
public sealed class AssignmentDetailMappingTests
{
    [Fact]
    public async Task Detail_carries_the_creation_date_the_primary_department_and_each_sections_department()
    {
        var created = new DateTime(2026, 3, 4, 10, 0, 0);
        var assignment = Assignment.Create(Guid.NewGuid(), "Task", "", 2026, 1, null, null,
            new DateTime(2026, 3, 4), new DateTime(2026, 12, 31), 0, created);
        assignment.AddDepartment(7, new DepartmentEntity { Id = 7, Code = 1000, DepartmentName = "Department A", Abbreviation = "FIN" });
        assignment.AddDepartment(9, new DepartmentEntity { Id = 9, Code = 2000, DepartmentName = "Department B", Abbreviation = "OPS" });
        assignment.SetPrimaryDepartment(7);
        assignment.AssignHierarchyPath(HierarchyId.Parse("/4/2/"));
        assignment.AddSection(new Section { Id = 1, DepartmentId = 9, Name = "Planning office" });
        assignment.AddSection(new Section { Id = 2, DepartmentId = 7, Name = "Accounting" });

        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.GetDetailByIdAsync(5).Returns(assignment);
        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(Arg.Any<Guid>()).Returns(new DirectoryPerson { DisplayName = "Sam" });
        var sut = new GetAssignmentDetailHandler(uow, directory, Substitute.For<IAssignmentVisibilityResolver>());

        var detail = await sut.Handle(new GetAssignmentDetailQuery(5), CancellationToken.None);

        detail.DateCreated.ShouldBe(created);
        detail.PrimaryDepartmentId.ShouldBe(7);
        detail.Depth.ShouldBe(2);
        detail.Sections.Select(c => (c.Name, c.DepartmentId)).ShouldBe([("Planning office", 9), ("Accounting", 7)]);
    }
}
