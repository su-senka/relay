using DocumentFormat.OpenXml.Bibliography;
using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Reservations.Models;
using Relay.Core.Features.Persons.Contracts;
using Relay.Core.Features.Reservations.Contracts;

namespace Relay.Core.Features.Reservations.Queries.GetCommonUnusedReservedNumbers;

public class GetCommonUnusedReservedNumbersHandler(IUnitOfWork unitOfWork, IPeopleDirectory directory, IPersonsMapper personsMapper) : IRequestHandler<GetCommonUnusedReservedNumbersQuery, IReadOnlyList<ReservationResponse>>
{
    public async Task<IReadOnlyList<ReservationResponse>> Handle(GetCommonUnusedReservedNumbersQuery request, CancellationToken cancellationToken)
    {
        var departmentIds = request.DepartmentIds;
        var year = request.Year;

        var reservations = await GetDepartmentsUnusedReservations(departmentIds.First(), year);

        foreach (var id in departmentIds)
        {
            if (departmentIds.ToList().IndexOf(id) == 0)
                continue;
            var unusedReservations = await GetDepartmentsUnusedReservations(id, year);
            reservations = from a in reservations
                           join b in unusedReservations
                           on a.Number equals b.Number
                           select new ReservedNumber { Number = a.Number, Year = year, ReservationId = a.ReservationId };
        }

        var reservedBOs = await Task.WhenAll(reservations.Select(MapReservedNumberToReservedNumberBo));

        var result = reservedBOs.Select(bo => new ReservationResponse
        {
            Guid = bo.Guid,
            Number = bo.Number,
            DepartmentId = bo.DepartmentId,
            Year = bo.Year,
            Owner = new PersonResponse
            {
                Guid = bo.Owner.Guid,
                DisplayName = bo.Owner.DisplayName,
                Username = bo.Owner.Username,
                Email = bo.Owner.Email
            },
            Note = bo.Note,
            AssignmentId = bo.AssignmentId,
            AssignmentName = bo.AssignmentName
        }).ToList();

        return result;
    }

    private async Task<IEnumerable<ReservedNumber>> GetDepartmentsUnusedReservations(int id, int year)
    {
        var allNumbers = await unitOfWork.ReservationsRepository.GetReservedNumbersByDepartmentIdAsync(id, year);
        var unusedReservations = allNumbers.Where(x => x.AssignmentId == null);
        return unusedReservations;
    }

    public async Task<ReservedNumberBo> MapReservedNumberToReservedNumberBo(ReservedNumber source)
    {
        var reservationBo = new ReservedNumberBo
        {
            Guid = source.ReservationId,
            Number = source.Number,
            AssignmentId = source.AssignmentId,
            DepartmentId = source.DepartmentId,
            Note = source.Note,
            Owner = personsMapper.ToPersonDto(await directory.GetPersonAsync(source.OwnerId)),
            Year = source.Year,
            AssignmentName = source.Assignment?.Name ?? string.Empty
        };
        return reservationBo;
    }
}
