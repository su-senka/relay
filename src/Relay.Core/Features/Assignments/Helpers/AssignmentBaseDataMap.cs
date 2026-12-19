using Relay.Core.Contracts.People;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Models;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Features.Reservations.Models;
using Relay.Core.Features.Departments.Models;
using Relay.Core.Common;

namespace Relay.Core.Features.Assignments.Helpers;

internal static class AssignmentBaseDataMap
{
    internal static async Task<IReadOnlyDictionary<Guid, PersonDto>> FetchAdUsersAsync(
        IPeopleDirectory directory, IEnumerable<Guid> guids)
    {
        var distinct = guids.Distinct().ToArray();
        var users = await Task.WhenAll(distinct.Select(directory.GetPersonAsync));
        return distinct.Zip(users).ToDictionary(t => t.First, t => ToPersonDto(t.Second));
    }

    internal static IEnumerable<Guid> CollectAdGuids(Assignment a)
    {
        foreach (var au in a.AssignmentDepartments)
            foreach (var admin in au.Department.Admins)
                yield return admin.GUID;

        foreach (var r in a.UsedReservations)
            yield return r.OwnerId;

        if (a.TransferedFrom is not null)
            foreach (var g in CollectAdGuids(a.TransferedFrom))
                yield return g;
    }

    internal static AssignmentBaseData Map(
        Assignment a, IReadOnlyDictionary<Guid, PersonDto> adCache, bool isPinned = false)
    {
        var result = new AssignmentBaseData
        {
            Id = a.Id,
            ParentId = a.ParentId,
            Name = a.Name,
            Code = a.Code,
            DateCreated = a.DateCreated,
            Level = a.Level,
            IsTransfered = a.IsTransfered,
            Departments = a.AssignmentDepartments.Select(au => MapDepartment(au.Department, adCache)).ToList(),
            Reservations = a.UsedReservations.Select(r => MapReservation(r, adCache)).ToArray(),
            State = (AssignmentState)a.State,
            IsPinned = isPinned
        };

        if (a.TransferedFrom is not null)
            result.TransferedFromAssignment = Map(a.TransferedFrom, adCache);

        return result;
    }

    private static DepartmentDto MapDepartment(Department u, IReadOnlyDictionary<Guid, PersonDto> adCache)
        => new()
        {
            Id = u.Id,
            Code = u.Code,
            Admins = u.Admins.Select(a => adCache.GetValueOrDefault(a.GUID)).OfType<PersonDto>().ToList()
        };

    private static ReservedNumberBo MapReservation(
        ReservedNumber r, IReadOnlyDictionary<Guid, PersonDto> adCache)
        => new()
        {
            Guid = r.ReservationId,
            Number = r.Number,
            AssignmentId = r.AssignmentId,
            DepartmentId = r.DepartmentId,
            Note = r.Note,
            // Lookups miss for departed accounts. Owner is non-nullable by contract, so fall
            // back to an empty person rather than handing null to callers that dereference it.
            Owner = adCache.GetValueOrDefault(r.OwnerId) ?? new(),
            Year = r.Year,
            AssignmentName = r.Assignment?.Name ?? string.Empty
        };

    internal static PersonDto ToPersonDto(DirectoryPerson u)
        => new()
        {
            DisplayName = u.DisplayName,
            Guid = u.Guid,
            Username = u.Username,
            Email = u.Email
        };
}
