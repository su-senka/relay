using Relay.Core.Domain.Entities;

namespace Relay.Core.Contracts.Persistence.Repositories;

public interface IReservationsRepository
{
    Task<ReservedNumber> GetReservationByGuidAsync(Guid guid);
    Task<ReservedNumber> GetReservationByNumberAndYearAsync(int departmentId, short number, int year);

    /// <summary>The reservation, or null when there is none with that id.</summary>
    Task<ReservedNumber?> FindByGuidAsync(Guid guid);
    Task<bool> ExistsByNumberAndYearAsync(int departmentId, short number, int year, CancellationToken ct = default);
    Task<IEnumerable<ReservedNumber>> GetReservedNumbersByDepartmentIdAsync(int departmentId, int year);

    Task AddReservedNumberAsync(ReservedNumber sender);
    Task UpdateMultipleReservedNumbersAsync(List<ReservedNumber> toUpdate);
    Task RemoveReservedNumberAsync(Guid guid);

    /// <summary>
    /// Frees the reservations used by these assignments (<c>AssignmentId = null</c>), tracked and not saved.
    /// A hard delete freed them through the foreign key; a soft delete must do the same.
    /// </summary>
    Task ReleaseForAssignmentsAsync(IReadOnlyCollection<int> assignmentIds);
}
