using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Departments.Mapping;
using Relay.Core.Features.Departments.Queries.GetDepartmentByCode;

namespace Relay.Unit.Departments;

public sealed class GetDepartmentByCodeHandlerTests
{
    /// <summary>
    /// A user whose department code Relay had no department for got a 500 (ArgumentNullException) on every
    /// page load; seen on the demo prod during the 2026-11-04 load test. Unknown department is a 404.
    /// </summary>
    [Fact]
    public async Task Unknown_department_code_is_not_found()
    {
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var sut = new GetDepartmentByCodeHandler(unitOfWork, Substitute.For<IPeopleDirectory>(), new PersonsMapper(), new DepartmentsMapper());

        await Should.ThrowAsync<KeyNotFoundException>(() => sut.Handle(new GetDepartmentByCodeQuery(7935), CancellationToken.None));
    }
}
