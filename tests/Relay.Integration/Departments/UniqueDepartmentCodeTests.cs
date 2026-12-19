using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Departments.Commands.CreateDepartment;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Departments;

/// <summary>DATA-05: a department code is unique.</summary>
public sealed class UniqueDepartmentCodeTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();
        ctx.Departments.Add(new Department { Code = 6101, DepartmentName = "Existing", Abbreviation = "EX" });
        await ctx.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task Creating_a_department_with_an_existing_code_is_refused_and_adds_nothing()
    {
        await using var ctx = CreateContext();
        var before = await ctx.Departments.CountAsync(Ct);

        var result = await new CreateDepartmentCommandValidator(Uow(ctx)).ValidateAsync(new CreateDepartmentCommand(6101, "Next", "DA"), Ct);

        result.IsValid.ShouldBeFalse();
        result.Errors.Single().ErrorMessage.ShouldBe("A department with this number already exists.");
        (await new CreateDepartmentCommandValidator(Uow(ctx)).ValidateAsync(new CreateDepartmentCommand(6102, "New", "NO"), Ct)).IsValid.ShouldBeTrue();
        (await ctx.Departments.CountAsync(Ct)).ShouldBe(before);
    }

    [Fact]
    public async Task The_database_refuses_a_second_department_with_the_same_code()
    {
        await using var ctx = CreateContext();
        ctx.Departments.Add(new Department { Code = 6101, DepartmentName = "Duplicita", Abbreviation = "DU" });

        await Should.ThrowAsync<DbUpdateException>(() => ctx.SaveChangesAsync(Ct));
    }

    private static UnitOfWork Uow(RelayContext ctx) => new(
        ctx,
        new AssignmentRepository(ctx),
        Substitute.For<IAttachmentsRepository>(),
        Substitute.For<ICategoriesRepository>(),
        new SectionsRepository(ctx),
        Substitute.For<ICommentsRepo>(),
        Substitute.For<IPositionsRepository>(),
        new PeopleRepository(ctx, NullLogger<PeopleRepository>.Instance),
        new ReservationsRepository(ctx),
        new TagRepository(ctx),
        new DepartmentsRepository(ctx),
        Substitute.For<INotificationSettingsRepository>(),
        Substitute.For<INotificationRepository>(),
        Substitute.For<IProfilePhotoRepository>());
}
