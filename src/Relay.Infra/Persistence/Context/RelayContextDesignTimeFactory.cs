using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Relay.Infra.Persistence.Context;

// Used by `dotnet ef` only, so migrations can be added without a running database or the API host.
public sealed class RelayContextDesignTimeFactory : IDesignTimeDbContextFactory<RelayContext>
{
    public RelayContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<RelayContext>()
            .UseSqlServer("Server=localhost;Database=relaydb;Integrated Security=true", o => o.UseHierarchyId())
            .Options;

        return new RelayContext(options);
    }
}
