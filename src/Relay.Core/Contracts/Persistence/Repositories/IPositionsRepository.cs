using Relay.Core.Domain.Entities;

namespace Relay.Core.Contracts.Persistence.Repositories;

public interface IPositionsRepository
{
    Task<IEnumerable<Position>> GetAllAsync(int departmentId);
    Task<Position> GetByIdWithIncludesAsync(int positionId);
    Task<bool> AbbreviationExistsAsync(string abbreviation, int departmentId);

    Task AddAsync(Position newFunctionDb);
    Task UpdateAsync(Position updated);
}
