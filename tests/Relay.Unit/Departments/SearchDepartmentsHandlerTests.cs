using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Departments.Mapping;
using Relay.Core.Features.Departments.Queries.SearchDepartments;

namespace Relay.Unit.Departments;

public sealed class SearchDepartmentsHandlerTests
{
    /// <summary>
    /// The search fed the admin Departments list and every department picker, and it dropped the name and the
    /// abbreviation: rows showed only "1000", "2000".
    /// </summary>
    [Fact]
    public async Task Search_ReturnsTheDepartmentsNameAndAbbreviation()
    {
        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.DepartmentRepository.SearchByCodeAsync("_", 999).Returns(
        [
            new Relay.Core.Domain.Entities.Department { Code = 1000, DepartmentName = "Finance", Abbreviation = "FIN" },
        ]);
        var sut = new SearchDepartmentsHandler(unitOfWork, Substitute.For<IPeopleDirectory>(), new PersonsMapper(), new DepartmentsMapper());

        var result = await sut.Handle(new SearchDepartmentsQuery("_", 999, Guid.NewGuid().ToString(), true), CancellationToken.None);

        result.ShouldHaveSingleItem();
        result[0].Code.ShouldBe(1000);
        result[0].DepartmentName.ShouldBe("Finance");
        result[0].Abbreviation.ShouldBe("FIN");
    }
}
