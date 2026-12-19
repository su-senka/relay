using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Assignments.Authorization;

namespace Relay.Unit.Domain;

public sealed class AssignmentCodeGenerationTests
{
    private const int PrimaryDepartmentId = 10;
    private const int DepartmentCode = 5;

    private readonly IAssignmentRepository _assignments = Substitute.For<IAssignmentRepository>();
    private readonly IReservationsRepository _reservations = Substitute.For<IReservationsRepository>();
    private readonly IDepartmentsRepository _departments = Substitute.For<IDepartmentsRepository>();
    private readonly AssignmentDomainService _sut;

    public AssignmentCodeGenerationTests()
    {
        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.Returns(_assignments);
        uow.ReservationsRepository.Returns(_reservations);
        uow.DepartmentRepository.Returns(_departments);
        _departments.GetByIdAsync(PrimaryDepartmentId).Returns(new Core.Domain.Entities.Department { Code = DepartmentCode, DepartmentName = "U", Abbreviation = "U" });
        _sut = new AssignmentDomainService(uow);
    }

    private static Assignment Root(int year) => Assignment.Create(
        Guid.NewGuid(), "n", "", year, level: 1, parentId: null, categoryId: null,
        dateStarted: default, dateOfExpectedCompletion: default, percentFinished: 0, dateCreated: default);

    private static Assignment Child(int parentId, int year = 2026) => Assignment.Create(
        Guid.NewGuid(), "n", "", year, level: 2, parentId: parentId, categoryId: null,
        dateStarted: default, dateOfExpectedCompletion: default, percentFinished: 0, dateCreated: default);

    [Fact]
    public async Task Root_UsesDepartmentCode_Year_AndSequentialNumber()
    {
        _assignments.GetFirstUnusedPrimaryNumberAsync(2026, PrimaryDepartmentId).Returns(5);
        var a = Root(2026);

        await _sut.GenerateCodeAsync(a, PrimaryDepartmentId);

        a.Code.ShouldBe("5 26 005");
    }

    [Fact]
    public async Task Root_ReservedNumber_UsesReservation()
    {
        var reservationGuid = Guid.NewGuid();
        _reservations.GetReservationByGuidAsync(reservationGuid).Returns(new ReservedNumber { Number = 42 });
        var a = Root(2026);

        await _sut.GenerateCodeAsync(a, PrimaryDepartmentId, reservedNumberGuid: reservationGuid.ToString());

        a.Code.ShouldBe("5 26 042");
    }

    [Fact]
    public async Task Root_CustomCode_UsedVerbatim()
    {
        var a = Root(2026);

        await _sut.GenerateCodeAsync(a, PrimaryDepartmentId, customCode: "AB123");

        a.Code.ShouldBe("AB123");
    }

    [Fact]
    public async Task Root_TakesLastTwoDigitsOfYear()
    {
        _assignments.GetFirstUnusedPrimaryNumberAsync(2030, PrimaryDepartmentId).Returns(1);
        var a = Root(2030);

        await _sut.GenerateCodeAsync(a, PrimaryDepartmentId);

        a.Code.ShouldBe("5 30 001");
    }

    [Fact]
    public async Task Child_AppendsSpaceSeparatedSiblingTripleToParentCode()
    {
        var parent = Root(2026);
        parent.AssignCode("5 26 005");
        _assignments.GetByIdAsync(99).Returns(parent);
        _assignments.GetNumbersUnderCodeAsync("5 26 005").Returns([1, 2]);
        var child = Child(99);

        await _sut.GenerateCodeAsync(child, PrimaryDepartmentId);

        child.Code.ShouldBe("5 26 005 003");
    }

    [Fact]
    public async Task Child_AfterDeletedMiddleSibling_TakesMaxPlusOne_NotCountPlusOne()
    {
        var parent = Root(2026);
        parent.AssignCode("5 26 005");
        _assignments.GetByIdAsync(99).Returns(parent);
        _assignments.GetNumbersUnderCodeAsync("5 26 005").Returns([1, 3]);
        var child = Child(99);

        await _sut.GenerateCodeAsync(child, PrimaryDepartmentId);

        child.Code.ShouldBe("5 26 005 004");
    }

    [Fact]
    public async Task Child_CustomCode_WinsOverParentDerivation()
    {
        var child = Child(99);

        await _sut.GenerateCodeAsync(child, PrimaryDepartmentId, customCode: "5 27 005 003");

        child.Code.ShouldBe("5 27 005 003");
        await _assignments.DidNotReceive().CountSubordinates(
            Arg.Any<int>(), Arg.Any<AssignmentVisibilityContext>());
    }
}
