using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.Persistence.Repositories;

public class ReservationsRepository(RelayContext context) : IReservationsRepository
{
    public async Task<ReservedNumber> GetReservationByGuidAsync(Guid guid)
    {
        var reservation = await context.ReservedNumbers
            .SingleOrDefaultAsync(x => x.ReservationId == guid);

        return reservation ?? throw new ArgumentException(nameof(ReservedNumber));
    }

    public async Task AddReservedNumberAsync(ReservedNumber sender)
    {
        var exists = await context.ReservedNumbers.AnyAsync(x => x.Number == sender.Number && x.DepartmentId == sender.DepartmentId && sender.Year == x.Year);

        if (exists)
            throw new ArgumentException(null, nameof(sender));

        await context.ReservedNumbers.AddAsync(sender);
        await context.SaveChangesAsync();
    }

    public async Task<ReservedNumber> GetReservationByNumberAndYearAsync(int departmentId, short number, int year)
    {
        var department = await context.ReservedNumbers.SingleOrDefaultAsync(x => x.Number == number && x.Year == year && x.DepartmentId == departmentId);

        return department ?? throw new ArgumentException(nameof(ReservedNumber));
    }

    public async Task<bool> ExistsByNumberAndYearAsync(int departmentId, short number, int year, CancellationToken ct = default)
        => await context.ReservedNumbers.AnyAsync(x => x.Number == number && x.Year == year && x.DepartmentId == departmentId, ct);

    public async Task<IEnumerable<ReservedNumber>> GetReservedNumbersByDepartmentIdAsync(int departmentId, int year)
    {
        return await context.ReservedNumbers.Include(x => x.Assignment).Where(x => x.DepartmentId == departmentId && x.Year == year).ToListAsync();
    }

    public async Task UpdateMultipleReservedNumbersAsync(List<ReservedNumber> toUpdate)
    {
        context.ReservedNumbers.UpdateRange(toUpdate);
        await context.SaveChangesAsync();
    }
    public async Task RemoveReservedNumberAsync(Guid guid)
    {
        var reservation = await context.ReservedNumbers.FindAsync(guid)
            ?? throw new ArgumentException(null, nameof(guid));

        context.ReservedNumbers.Remove(reservation);
        await context.SaveChangesAsync();
    }
}
