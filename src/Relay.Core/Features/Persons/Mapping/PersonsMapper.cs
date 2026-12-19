using Relay.Core.Features.Persons.Models;
using Relay.Core.Common;

namespace Relay.Core.Features.Persons.Mapping;

public class PersonsMapper : IPersonsMapper
{
    public PersonDto ToPersonDto(DirectoryPerson activeDirectoryUser)
    {
        var cn = activeDirectoryUser.DisplayName;
        var personBo = new PersonDto
        {
            DisplayName = cn,
            Guid = activeDirectoryUser.Guid,
            Username = activeDirectoryUser.Username,
            Email = activeDirectoryUser.Email
        };

        return personBo;
    }
}
