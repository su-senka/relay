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

    Task BeginTransactionAsync();
    Task CommitTransactionAsync();
    Task RollbackTransactionAsync();
    Task SaveChangesAsync();
}
