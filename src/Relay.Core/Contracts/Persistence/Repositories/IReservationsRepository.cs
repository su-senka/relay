using Relay.Core.Domain.Entities;

namespace Relay.Core.Contracts.Persistence.Repositories;

public interface IReservationsRepository
{
    Task<ReservedNumber> GetReservationByGuidAsync(Guid guid);
    Task<ReservedNumber> GetReservationByNumberAndYearAsync(int departmentId, short number, int year);

    Task<bool> ExistsByNumberAndYearAsync(int departmentId, short number, int year, CancellationToken ct = default);
    Task<IEnumerable<ReservedNumber>> GetReservedNumbersByDepartmentIdAsync(int departmentId, int year);

    Task AddReservedNumberAsync(ReservedNumber sender);
    Task UpdateMultipleReservedNumbersAsync(List<ReservedNumber> toUpdate);
    Task RemoveReservedNumberAsync(Guid guid);
}
