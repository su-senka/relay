using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;

namespace Relay.Core.Features.Persons.Queries.GetPersonContact;

/// <summary>A person's contact card for the hover on a name.</summary>
public record GetPersonContactQuery(Guid Guid) : IRequest<PersonContactResponse>;

public record PersonContactResponse
{
    public required string Guid { get; init; }
    public required string DisplayName { get; init; }
    public required string Email { get; init; }
}

public class GetPersonContactHandler(IPeopleDirectory directory) : IRequestHandler<GetPersonContactQuery, PersonContactResponse>
{
    public async Task<PersonContactResponse> Handle(GetPersonContactQuery request, CancellationToken cancellationToken)
    {
        var person = await directory.GetPersonAsync(request.Guid);
        if (person.IsNotFound)
            throw new KeyNotFoundException($"Person {request.Guid} was not found.");

        return new PersonContactResponse
        {
            Guid = person.Guid,
            DisplayName = person.DisplayName,
            Email = person.Email,
        };
    }
}
