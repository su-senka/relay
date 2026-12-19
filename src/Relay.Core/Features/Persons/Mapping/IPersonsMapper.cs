using Relay.Core.Features.Persons.Models;
using Relay.Core.Common;

namespace Relay.Core.Features.Persons.Mapping;

public interface IPersonsMapper
{
    PersonDto ToPersonDto(DirectoryPerson activeDirectoryUser);
}
