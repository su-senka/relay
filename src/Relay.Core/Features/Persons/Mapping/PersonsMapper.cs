using Relay.Core.Features.Persons.Models;
using Relay.Core.Common;

namespace Relay.Core.Features.Persons.Mapping;

public class PersonsMapper : IPersonsMapper
{
    public PersonDto ToPersonDto(DirectoryPerson directoryPerson)
    {
        var cn = directoryPerson.DisplayName;
        var personBo = new PersonDto
        {
            DisplayName = cn,
            Guid = directoryPerson.Guid,
            Username = directoryPerson.Username,
            Email = directoryPerson.Email
        };

        return personBo;
    }
}
