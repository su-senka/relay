using Microsoft.EntityFrameworkCore.Storage;
using Relay.Core.Contracts.Persistence.Repositories;

namespace Relay.Core.Contracts.Persistence;

public interface IUnitOfWork
{
    IAssignmentRepository AssignmentRepository { get; }
    IAttachmentsRepository AttachmentsRepository { get; }
    ICategoriesRepository CategoriesRepository { get; }
    ISectionsRepository SectionsRepository { get; }
    ICommentsRepo CommentsRepository { get; }
    IPositionsRepository PositionsRepository { get; }
    IPeopleRepository PeopleRepository { get; }
    IReservationsRepository ReservationsRepository { get; }
    ITagRepository TagRepository { get; }
    IDepartmentsRepository DepartmentRepository { get; }
    INotificationSettingsRepository NotificationSettingsRepository { get; }
    INotificationRepository NotificationRepository { get; }
    IProfilePhotoRepository ProfilePhotoRepository { get; }

    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Serialises hierarchy-path and code allocation until the current transaction ends: both are
    /// "last one + 1" reads, so two concurrent creates would otherwise pick the same value.
    /// </summary>
    Task AcquireAllocationLockAsync(CancellationToken cancellationToken = default);

    Task BeginTransactionAsync();
    Task CommitTransactionAsync();
    Task RollbackTransactionAsync();
    Task SaveChangesAsync();
}
