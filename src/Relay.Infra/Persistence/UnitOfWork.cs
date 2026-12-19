using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.Persistence;

public class UnitOfWork(
    RelayContext context,
    IAssignmentRepository assignmentRepository,
    IAttachmentsRepository attachmentsRepository,
    ICategoriesRepository categoriesRepository,
    ISectionsRepository sectionsRepository,
    ICommentsRepo commentsRepo,
    IPositionsRepository positionsRepository,
    IPeopleRepository peopleRepository,
    IReservationsRepository reservationsRepository,
    ITagRepository tagRepository,
    IDepartmentsRepository departmentsRepository,
    INotificationSettingsRepository notificationSettingsRepository,
    INotificationRepository notificationRepository,
    IProfilePhotoRepository profilePhotoRepository)
    : IUnitOfWork
{
    public IAssignmentRepository AssignmentRepository { get; } = assignmentRepository;
    public IAttachmentsRepository AttachmentsRepository { get; } = attachmentsRepository;
    public ICategoriesRepository CategoriesRepository { get; } = categoriesRepository;
    public ISectionsRepository SectionsRepository { get; } = sectionsRepository;
    public ICommentsRepo CommentsRepository { get; } = commentsRepo;
    public IPositionsRepository PositionsRepository { get; } = positionsRepository;
    public IPeopleRepository PeopleRepository { get; } = peopleRepository;
    public IReservationsRepository ReservationsRepository { get; } = reservationsRepository;
    public ITagRepository TagRepository { get; } = tagRepository;
    public IDepartmentsRepository DepartmentRepository { get; } = departmentsRepository;
    public INotificationSettingsRepository NotificationSettingsRepository { get; } = notificationSettingsRepository;
    public INotificationRepository NotificationRepository { get; } = notificationRepository;
    public IProfilePhotoRepository ProfilePhotoRepository { get; } = profilePhotoRepository;

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        return context.Database.BeginTransactionAsync(cancellationToken);
    }

    public Task AcquireAllocationLockAsync(CancellationToken cancellationToken = default) =>
        context.Database.ExecuteSqlRawAsync(
            """
            DECLARE @result int;
            EXEC @result = sp_getapplock @Resource = N'assignment-allocation', @LockMode = 'Exclusive',
                @LockOwner = 'Transaction', @LockTimeout = 15000;
            IF @result < 0 THROW 50001, 'Timed out waiting for the assignment allocation lock.', 1;
            """,
            cancellationToken);

    public async Task BeginTransactionAsync()
    {
        await context.Database.BeginTransactionAsync();
    }

    public async Task CommitTransactionAsync()
    {
        await context.SaveChangesAsync();
        await context.Database.CommitTransactionAsync();
    }

    public async Task RollbackTransactionAsync()
    {
        await context.Database.RollbackTransactionAsync();
    }

    public async Task SaveChangesAsync()
    {
        await context.SaveChangesAsync();
    }
}
