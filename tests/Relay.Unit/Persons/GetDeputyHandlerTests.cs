using NSubstitute;
using Shouldly;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Persons.Queries.GetDeputy;

namespace Relay.Unit.Persons;

public sealed class GetDeputyHandlerTests
{
    /// <summary>
    /// A person with no People row asked for their deputy and got a 500 (bare Exception from
    /// GetByGuidAsync); seen on the demo prod during the 2026-11-04 load test. No row, no deputy.
    /// </summary>
    [Fact]
    public async Task Unknown_person_has_no_deputy()
    {
        var unitOfWork = Substitute.For<IUnitOfWork>();
        var directory = Substitute.For<IPeopleDirectory>();
        var sut = new GetDeputyHandler(unitOfWork, directory, new PersonsMapper());

        var result = await sut.Handle(new GetDeputyQuery(Guid.NewGuid()), CancellationToken.None);

        result.Deputy.ShouldBeNull();
        await directory.DidNotReceiveWithAnyArgs().GetPersonAsync(default);
    }
}
