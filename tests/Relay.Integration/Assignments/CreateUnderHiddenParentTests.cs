using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Commands.CreateAssignment;
using Relay.Core.Features.Assignments.Contracts.Commands.CreateAssignment;
using Relay.Core.Features.Assignments.Validation;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// SEC-12: the create validator runs before authorization, so a sub-task request under a parent the
/// caller cannot open must answer like a missing parent, not with that parent's dates or departments.
/// </summary>
public sealed class CreateUnderHiddenParentTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly DateTime LockedDue = new(2026, 12, 31);

    private readonly Guid _lockOwner = Guid.NewGuid();
    private readonly Guid _outsider = Guid.NewGuid();
    private int _locked;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var departmentA = new Department { Code = 10, DepartmentName = "A", Abbreviation = "A" };
        ctx.Departments.Add(departmentA);
        ctx.People.AddRange(new Person { GUID = _lockOwner }, new Person { GUID = _outsider });
        await ctx.SaveChangesAsync(ct);

        var locked = Assignment.Create(_lockOwner, "10 26 001", "", 2026, 1, null, null,
            new DateTime(2026, 1, 1), LockedDue, 0, DateTime.UtcNow);
        locked.AssignHierarchyPath(HierarchyId.Parse("/1/"));
        locked.AssignCode("10 26 001");
        locked.SetPrimaryDepartment(departmentA.Id);
        locked.Lock(_lockOwner, DateTime.UtcNow);
        ctx.Assignments.Add(locked);
        await ctx.SaveChangesAsync(ct);
        _locked = locked.Id;
    }

    [Fact]
    public async Task An_outsider_gets_the_missing_parent_answer_and_none_of_its_dates()
    {
        var errors = await ValidateAs(_outsider);

        var parentErrors = errors.Where(e => e.PropertyName is "Request.ParentId"
            or "Request.DateOfExpectedCompletion" or "Request.DateStarted" or "Request.SectionIds").ToList();
        parentErrors.Count.ShouldBe(1);
        parentErrors[0].PropertyName.ShouldBe("Request.ParentId");
        parentErrors[0].ErrorMessage.ShouldBe("The parent task doesn't exist.");
        errors.ShouldNotContain(e => e.ErrorMessage.Contains(AssignmentRules.DueAfterParent(LockedDue)));
    }

    [Fact]
    public async Task The_lock_owner_still_gets_the_date_rule()
    {
        var errors = await ValidateAs(_lockOwner);

        errors.ShouldContain(e => e.ErrorMessage == AssignmentRules.DueAfterParent(LockedDue));
        errors.ShouldNotContain(e => e.ErrorMessage == "The parent task doesn't exist.");
    }

    private async Task<List<FluentValidation.Results.ValidationFailure>> ValidateAs(Guid user)
    {
        await using var ctx = CreateContext();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, user.ToString()), new Claim(Relay.Core.Extensions.RelayClaimTypes.Department, "10")], "test"));
        var current = Substitute.For<ICurrentUserPrincipal>();
        current.Principal.Returns(principal);

        var uow = Substitute.For<IUnitOfWork>();
        uow.AssignmentRepository.Returns(new AssignmentRepository(ctx));
        uow.DepartmentRepository.Returns(new DepartmentsRepository(ctx));
        uow.SectionsRepository.Returns(new SectionsRepository(ctx));
        uow.ReservationsRepository.Returns(new ReservationsRepository(ctx));
        uow.PeopleRepository.Returns(new PeopleRepository(ctx, Substitute.For<Microsoft.Extensions.Logging.ILogger<PeopleRepository>>()));

        var validator = new CreateAssignmentCommandValidator(uow, new AssignmentVisibilityResolver(current, uow));
        var request = new CreateAssignmentRequest
        {
            Name = "Sub", Year = 2026, ParentId = _locked,
            DateStarted = new DateTime(2026, 2, 1), DateOfExpectedCompletion = new DateTime(2030, 1, 1),
            SolverGuids = [_outsider.ToString()], SectionIds = [999],
        };
        var result = await validator.ValidateAsync(
            new CreateAssignmentCommand(request, user.ToString(), IsAdmin: true, AllowBackdatedTaskDays: 0),
            TestContext.Current.CancellationToken);
        return result.Errors;
    }
}
