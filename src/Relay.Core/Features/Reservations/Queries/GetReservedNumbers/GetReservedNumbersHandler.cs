using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Reservations.Models;
using Relay.Core.Features.Persons.Contracts;
using Relay.Core.Features.Reservations.Contracts;

namespace Relay.Core.Features.Reservations.Queries.GetReservedNumbers;

public class GetReservedNumbersHandler(IUnitOfWork unitOfWork, IPersonsMapper personsMapper, IPeopleDirectory directory) : IRequestHandler<GetReservedNumbersQuery, IReadOnlyList<ReservationResponse>>
{
    public async Task<IReadOnlyList<ReservationResponse>> Handle(GetReservedNumbersQuery request, CancellationToken cancellationToken)
    {
        var entities = await unitOfWork.ReservationsRepository.GetReservedNumbersByDepartmentIdAsync(request.DepartmentId, request.Year);
        var reservedBOs = await Task.WhenAll(entities.Select(MapReservedNumberToReservedNumberBo));

        var reservations = reservedBOs.Select(bo => new ReservationResponse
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

        return reservations;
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
