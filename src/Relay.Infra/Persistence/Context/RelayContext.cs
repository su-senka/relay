using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Wopi;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Auditing;

namespace Relay.Infra.Persistence.Context;

public class RelayContext : DbContext, IWopiLockDbContext
{
    public const string ConnectionStringKey = "relaydb";

    public RelayContext()
    {
    }
    public RelayContext(DbContextOptions<RelayContext> options) : base(options)
    {
    }

    public DbSet<Assignment> Assignments { get; set; }
    public DbSet<Attachment> Attachments { get; set; }
    public DbSet<Category> Categories { get; set; }
    public DbSet<Comment> Comments { get; set; }
    public DbSet<Section> Sections { get; set; }
    public DbSet<Person> People { get; set; }
    public DbSet<Department> Departments { get; set; }
    public DbSet<ReservedNumber> ReservedNumbers { get; set; }
    public DbSet<Configuration> Configuration { get; set; }
    public DbSet<AssignmentPerson> AssignmentPeople { get; set; }
    public DbSet<AssignmentDepartment> AssignmentDepartments { get; set; }
    public DbSet<AssignmentLink> AssignmentLinks => Set<AssignmentLink>();
    public DbSet<AssignmentView> AssignmentViews => Set<AssignmentView>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<Position> Positions { get; set; }
    public DbSet<Tag> Tags { get; set; }
    public DbSet<TaskUserNotification> TaskUserNotifications { get; set; }
    public DbSet<Notification> Notifications { get; set; }
    public DbSet<ProfilePhoto> ProfilePhotos { get; set; }
    public DbSet<WopiLock> WopiLocks { get; set; }

    public DbSet<AssignmentChangeLogEntry> ChangeLog => Set<AssignmentChangeLogEntry>();
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ConfigureAuditing();

        ConfigureAssignment(modelBuilder);
        ConfigureConfiguration(modelBuilder);
        ConfigurePosition(modelBuilder);
        ConfigureReservedNumber(modelBuilder);
        ConfigureComment(modelBuilder);
        ConfigureAttachment(modelBuilder);
        ConfigureCategories(modelBuilder);
        ConfigureSection(modelBuilder);
        ConfigurePerson(modelBuilder);
        ConfigureDepartment(modelBuilder);
        ConfigureAssignmentPeople(modelBuilder);
        ConfigureAssignmentDepartment(modelBuilder);
        ConfigureAssignmentLink(modelBuilder);
        ConfigureAssignmentView(modelBuilder);
        ConfigureTeam(modelBuilder);
        ConfigureTaskUserNotification(modelBuilder);
        ConfigureNotification(modelBuilder);
        ConfigureProfilePhoto(modelBuilder);
        ConfigureWopiLock(modelBuilder);
    }

    private static void ConfigurePosition(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Position>().HasKey(x => x.Id);
        modelBuilder.Entity<Position>().HasOne(x => x.Manager).WithMany().HasForeignKey(x => x.ManagerGuid).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Position>().HasOne(x => x.Department).WithMany(x => x.Positions).HasForeignKey(x => x.DepartmentId);
    }

    private static void ConfigureConfiguration(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Configuration>().HasKey(u => u.Id);
        modelBuilder.Entity<Configuration>().HasOne(x => x.Department).WithOne(x => x.Configuration).IsRequired().HasForeignKey<Configuration>(x => x.DepartmentId);
    }

    private static void ConfigureDepartment(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Department>().HasKey(x => x.Id);
        modelBuilder.Entity<Department>().HasIndex(x => x.Code).IsUnique();
    }

    private static void ConfigureReservedNumber(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ReservedNumber>().HasKey(x => x.ReservationId);
        modelBuilder.Entity<ReservedNumber>().HasIndex(x => new { x.DepartmentId, x.Year, x.Number }).IsUnique();
        modelBuilder.Entity<ReservedNumber>().HasOne(c => c.Department).WithMany(c => c.ReservedNumbers).HasForeignKey(x => x.DepartmentId);
        modelBuilder.Entity<ReservedNumber>().HasOne(o => o.Owner).WithMany(r => r.OwnedReservations).IsRequired().HasForeignKey(o => o.OwnerId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<ReservedNumber>().HasOne(c => c.Assignment).WithMany(x => x.UsedReservations).IsRequired(false).HasForeignKey(x => x.AssignmentId).OnDelete(DeleteBehavior.SetNull);
    }

    private static void ConfigureSection(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Section>().HasKey(x => x.Id);
        modelBuilder.Entity<Section>().HasOne(c => c.Department).WithMany(c => c.Sections).HasForeignKey(x => x.DepartmentId);
    }

    private static void ConfigureCategories(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Category>().HasKey(x => x.Id);
        modelBuilder.Entity<Category>().HasOne(c => c.Department).WithMany(c => c.Categories).HasForeignKey(c => c.DepartmentId);
    }

    private static void ConfigurePerson(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Person>().HasKey(x => x.GUID);
        modelBuilder.Entity<Person>().Property(x => x.Email).HasMaxLength(256);
        modelBuilder.Entity<Person>().HasOne(x => x.Department).WithMany(x => x.Members).IsRequired(false).HasForeignKey(x => x.DepartmentId);
        modelBuilder.Entity<Person>().HasOne(x => x.Deputy).WithMany(x => x.Delegators).IsRequired(false).HasForeignKey(x => x.DeputyGuid).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Person>().HasMany(x => x.PinnedAssignments).WithMany(x => x.PinnedBy);
    }

    private static void ConfigureAttachment(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Attachment>().HasKey(x => x.Id);
        modelBuilder.Entity<Attachment>().HasOne(x => x.Author).WithMany(x => x.Attachments).HasForeignKey(x => x.AuthorGuid).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Attachment>().HasOne(x => x.Assignment).WithMany(x => x.Attachments).HasForeignKey(x => x.AssignmentId);

        // Filtered on active rows: hiding an attachment has to free its name for re-upload.
        modelBuilder.Entity<Attachment>()
            .HasIndex(x => new { x.AssignmentId, x.Name })
            .IsUnique()
            .HasFilter("[IsHidden] = 0")
            .HasDatabaseName("IX_Attachments_AssignmentId_Name_Active");
    }

    private static void ConfigureComment(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Comment>().HasKey(x => x.Id);
        modelBuilder.Entity<Comment>().HasOne(x => x.Assignment).WithMany(x => x.Comments).HasForeignKey(x => x.AssignmentId);
        modelBuilder.Entity<Comment>().HasOne(x => x.Author).WithMany(x => x.Comments).HasForeignKey(x => x.AuthorGuid).OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureAssignmentDepartment(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AssignmentDepartment>().HasKey(x => x.Id);
        modelBuilder.Entity<AssignmentDepartment>().HasOne(a => a.Assignment).WithMany(x => x.AssignmentDepartments).HasForeignKey(c => c.AssignmentId);
        modelBuilder.Entity<AssignmentDepartment>().HasOne(a => a.Department).WithMany(x => x.AssignmentDepartments).HasForeignKey(c => c.DepartmentId);
    }

    private static void ConfigureAssignmentPeople(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AssignmentPerson>().HasKey(x => x.Id);
        modelBuilder.Entity<AssignmentPerson>().HasOne(x => x.Person).WithMany(x => x.AssignmentPeople).HasForeignKey(c => c.PersonGuid);
        modelBuilder.Entity<AssignmentPerson>().HasOne(x => x.Assignment).WithMany(x => x.AssignmentPeople).HasForeignKey(c => c.AssignmentId);
    }

    /// <summary>
    /// "Related to": one row per pair, lower id first. SQL Server allows
    /// only one cascading path from Assignments, so neither key cascades in the database. The app deletes
    /// softly (the query filter below hides a deleted end's links); a hard delete through
    /// <c>AssignmentRepository.RemoveAsync</c> removes them.
    /// </summary>
    private static void ConfigureAssignmentLink(ModelBuilder modelBuilder)
    {
        var link = modelBuilder.Entity<AssignmentLink>();
        link.ToTable("AssignmentLinks", t => t.HasCheckConstraint("CK_AssignmentLinks_Order", "[AssignmentAId] < [AssignmentBId]"));
        link.HasKey(x => x.Id);
        link.HasOne(x => x.AssignmentA).WithMany().HasForeignKey(x => x.AssignmentAId).OnDelete(DeleteBehavior.ClientCascade);
        link.HasOne(x => x.AssignmentB).WithMany().HasForeignKey(x => x.AssignmentBId).OnDelete(DeleteBehavior.ClientCascade);
        link.HasIndex(x => new { x.AssignmentAId, x.AssignmentBId, x.Kind }).IsUnique();
        link.HasIndex(x => x.AssignmentBId);
        link.Property(x => x.Kind).HasConversion<int>();
        // A soft-deleted end hides the link, as it hides the task.
        link.HasQueryFilter(x => x.AssignmentA.DeletedAtUtc == null && x.AssignmentB.DeletedAtUtc == null);
    }

    /// <summary>
    /// My work's "Viewed". No key to People: a person is read from
    /// the directory and may have no row there, as the change log's actor has none.
    /// </summary>
    private static void ConfigureAssignmentView(ModelBuilder modelBuilder)
    {
        var view = modelBuilder.Entity<AssignmentView>();
        view.ToTable("AssignmentViews");
        view.HasKey(x => new { x.PersonGuid, x.AssignmentId });
        view.HasOne(x => x.Assignment).WithMany().HasForeignKey(x => x.AssignmentId).OnDelete(DeleteBehavior.Cascade);
        view.HasIndex(x => new { x.PersonGuid, x.LastViewedAtUtc });
        view.HasQueryFilter(x => x.Assignment.DeletedAtUtc == null);
    }

    /// <summary>"Teams". A name is unique within its department.</summary>
    private static void ConfigureTeam(ModelBuilder modelBuilder)
    {
        var team = modelBuilder.Entity<Team>();
        team.ToTable("Teams");
        team.HasKey(x => x.Id);
        team.Property(x => x.Name).HasMaxLength(Team.NameLength);
        team.Property(x => x.Description).HasMaxLength(Team.DescriptionLength);
        team.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        team.HasIndex(x => new { x.DepartmentId, x.Name }).IsUnique();

        var member = modelBuilder.Entity<TeamMember>();
        member.ToTable("TeamMembers");
        member.HasKey(x => new { x.TeamId, x.PersonGuid });
        member.HasOne(x => x.Team).WithMany(x => x.Members).HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.Cascade);
        member.HasOne(x => x.Person).WithMany().HasForeignKey(x => x.PersonGuid).OnDelete(DeleteBehavior.Restrict);
        member.HasIndex(x => x.PersonGuid);
    }

    private static void ConfigureTaskUserNotification(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TaskUserNotification>().HasKey(x => new { x.UserId, x.TaskId });
        modelBuilder.Entity<TaskUserNotification>()
            .HasOne(x => x.User).WithMany(x => x.NotificationSettings)
            .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<TaskUserNotification>()
            .HasOne(x => x.Task).WithMany(x => x.NotificationSettings)
            .HasForeignKey(x => x.TaskId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<TaskUserNotification>()
            .Property(x => x.Settings).HasConversion<int>();
    }

    private static void ConfigureNotification(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Notification>().HasKey(x => x.Id);
        modelBuilder.Entity<Notification>().HasIndex(x => new { x.UserId, x.ReadAt });
        modelBuilder.Entity<Notification>()
            .HasOne(x => x.User).WithMany()
            .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Notification>()
            .HasOne(x => x.Assignment).WithMany()
            .HasForeignKey(x => x.AssignmentId).IsRequired(false).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<Notification>()
            .Property(x => x.Type).HasConversion<int>();

        modelBuilder.Entity<Notification>()
            .Property(x => x.DispatchKey).HasMaxLength(200);
        // Collapses duplicate outbox dispatches per user. Notifications without a dispatch
        // key are deliberately exempt, so the index is filtered rather than unique outright.
        modelBuilder.Entity<Notification>()
            .HasIndex(x => new { x.DispatchKey, x.UserId })
            .IsUnique()
            .HasFilter("[DispatchKey] IS NOT NULL");
    }

    private static void ConfigureProfilePhoto(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProfilePhoto>().HasKey(x => x.PersonGuid);
        modelBuilder.Entity<ProfilePhoto>().Property(x => x.PersonGuid).ValueGeneratedNever();
        modelBuilder.Entity<ProfilePhoto>().Property(x => x.ContentType).HasMaxLength(50);
        modelBuilder.Entity<ProfilePhoto>()
            .HasOne<Person>().WithOne()
            .HasForeignKey<ProfilePhoto>(x => x.PersonGuid)
            .OnDelete(DeleteBehavior.Cascade);
    }

    private static void ConfigureWopiLock(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WopiLock>().HasKey(x => x.AttachmentId);

        modelBuilder.Entity<WopiLock>().Property(x => x.AttachmentId).ValueGeneratedNever();
        modelBuilder.Entity<WopiLock>().Property(x => x.RowVersion).IsRowVersion();
    }

    private static void ConfigureAssignment(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Assignment>().HasKey(x => x.Id);
        modelBuilder.Entity<Assignment>().HasIndex(x => x.Id);
        modelBuilder.Entity<Assignment>().HasIndex(x => x.PublicId).IsUnique();
        modelBuilder.Entity<Assignment>().HasOne(c => c.Category).WithMany(a => a.Assignments).HasForeignKey(c => c.CategoryId).OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<Assignment>().HasOne(c => c.CreatedBy).WithMany(x => x.CreatedAssignments).IsRequired().HasForeignKey(x => x.CreatedByGuid).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Assignment>().HasOne(x => x.Responsible).WithMany().IsRequired().HasForeignKey(x => x.ResponsibleGuid).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Assignment>().HasOne(x => x.Position).WithMany().HasForeignKey(x => x.PositionId).IsRequired(false).OnDelete(DeleteBehavior.ClientSetNull);
        modelBuilder.Entity<Assignment>().HasOne(x => x.PrimaryDepartment).WithMany(u => u.PrimaryAssignments).IsRequired().HasForeignKey(x => x.PrimaryDepartmentId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Assignment>().HasOne(x => x.Parent).WithMany(a => a.Subordinates).HasForeignKey(x => x.ParentId).IsRequired(false);
        modelBuilder.Entity<Assignment>().Property(h => h.HierarchyPath).HasColumnType("hierarchyid");
        modelBuilder.Entity<Assignment>().HasIndex(e => e.HierarchyPath).IsUnique();
        // Reopening a task finds what its cancel carried along; null for nearly every row.
        modelBuilder.Entity<Assignment>().HasIndex(e => e.CanceledByAncestorId).HasFilter("[CanceledByAncestorId] IS NOT NULL");

        // Codes are unique among live assignments only: soft-deleting one returns its number
        // to the department/year sequence so a transfer can reuse the slot.
        modelBuilder.Entity<Assignment>()
            .HasIndex(x => x.Code)
            .IsUnique()
            .HasFilter("[DeletedAtUtc] IS NULL");

        modelBuilder.Entity<Assignment>()
            .Property(x => x.RowVersion)
            .IsRowVersion();

        // Locks are rare by design, so the lock-root fetch that every visibility-filtered read
        // performs is a tiny filtered-index scan rather than a pass over the whole table.
        modelBuilder.Entity<Assignment>()
            .HasIndex(x => x.LockedAtUtc)
            .HasFilter("[LockedAtUtc] IS NOT NULL");

        // Soft delete is an update, not a row removal, so temporal history keeps the pre-deletion
        // version. Audit and reconstruction reads must opt out with IgnoreQueryFilters.
        modelBuilder.Entity<Assignment>().HasQueryFilter(a => a.DeletedAtUtc == null);
        // Priorita is no longer used. The column stays, as a
        // shadow property, so legacy values survive and the change can be undone; new rows get 0.
        modelBuilder.Entity<Assignment>().Property<int>("Priority");
    }
}
