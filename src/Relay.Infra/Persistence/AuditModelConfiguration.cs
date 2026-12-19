using Microsoft.EntityFrameworkCore;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Auditing;

namespace Relay.Infra.Persistence;

public static class AuditModelConfiguration
{
    public static void ConfigureAuditing(this ModelBuilder modelBuilder)
    {
        ConfigureTemporal(modelBuilder);
        ConfigureAuditColumns(modelBuilder);
        ConfigureChangeLog(modelBuilder);
        ConfigureOutbox(modelBuilder);
    }

    private static void ConfigureTemporal(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Assignment>().ToTable("Assignments", t => t.IsTemporal());

        modelBuilder.Entity<AssignmentPerson>().ToTable("AssignmentPeople", t => t.IsTemporal());

        modelBuilder.Entity<Assignment>()
            .HasMany(a => a.Sections)
            .WithMany(c => c.Assignments)
            .UsingEntity(j => j.ToTable("AssignmentSection", t => t.IsTemporal()));

        modelBuilder.Entity<Assignment>()
            .HasMany(a => a.Tags)
            .WithMany()
            .UsingEntity(j => j.ToTable("AssignmentTag", t => t.IsTemporal()));

        modelBuilder.Entity<Assignment>()
            .HasMany(a => a.PinnedBy)
            .WithMany(p => p.PinnedAssignments)
            .UsingEntity(j => j.ToTable("AssignmentPinnedBy", t => t.IsTemporal()));
    }

    private static void ConfigureAuditColumns(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Assignment>()
            .Property<Guid?>(nameof(IAuditable.LastModifiedByGuid));

        modelBuilder.Entity<Assignment>()
            .Property<DateTime>(nameof(IAuditable.LastModifiedAtUtc));
    }

    private static void ConfigureChangeLog(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AssignmentChangeLogEntry>(b =>
        {
            b.ToTable("AssignmentChangeLog");
            b.HasKey(e => e.Id);

            b.Property(e => e.Kind).HasConversion<int>();

            b.Property(e => e.Note).HasMaxLength(10000);

            b.OwnsMany(e => e.Fields, owned =>
            {
                owned.ToJson();
                owned.Property(f => f.Field).HasMaxLength(100);
            });

            b.HasIndex(e => new { e.AssignmentId, e.OccurredAtUtc });
            b.HasIndex(e => e.CorrelationId);
            // My work's "Edited by me".
            b.HasIndex(e => new { e.ActorGuid, e.OccurredAtUtc });
        });
    }

    private static void ConfigureOutbox(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(b =>
        {
            b.ToTable("Outbox");
            b.HasKey(e => e.Id);
            b.Property(e => e.Type).HasMaxLength(200);
            b.Property(e => e.Error).HasMaxLength(4000);

            b.Property(e => e.CoalesceKey).HasMaxLength(100);

            b.HasIndex(e => new { e.ProcessedAtUtc, e.Id });
            b.HasIndex(e => e.CoalesceKey).HasFilter("[CoalesceKey] IS NOT NULL AND [ProcessedAtUtc] IS NULL");
        });
    }
}
