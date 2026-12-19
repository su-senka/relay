using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Features.Assignments.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Notifications.Configuration;
using Relay.Core.Features.Persons.Mapping;
using Relay.Infra.Persistence;
using Relay.Infra.Persistence.Context;
using Relay.Infra.Persistence.Repositories;

namespace Relay.Integration.Infrastructure;

/// <summary>
/// An inline edit as the API runs it: a fresh scope with its own
/// context, audit context and interceptor, the real repositories the edits read.
/// </summary>
public static class InlineEdits
{
    public static Task<byte[]> SendAsync(
        string connectionString,
        Guid actor,
        object command,
        int coalesceSeconds = 300,
        IPeopleDirectory? directory = null,
        IPersonsMapper? mapper = null)
        => RunAsync(connectionString, actor, (session, _) =>
        {
            var ct = TestContext.Current.CancellationToken;
            var handler = new InlineEditHandler(session);
            return command switch
            {
                PatchAssignmentCommand c => handler.Handle(c, ct),
                AddAssignmentPersonCommand c => handler.Handle(c, ct),
                RemoveAssignmentPersonCommand c => handler.Handle(c, ct),
                SetAssignmentSolverCommand c => handler.Handle(c, ct),
                AddAssignmentTagCommand c => handler.Handle(c, ct),
                RemoveAssignmentTagCommand c => handler.Handle(c, ct),
                AddAssignmentSectionCommand c => handler.Handle(c, ct),
                RemoveAssignmentSectionCommand c => handler.Handle(c, ct),
                _ => throw new ArgumentOutOfRangeException(nameof(command)),
            };
        }, coalesceSeconds, directory, mapper);

    /// <summary>Another handler built on the session (a group added to a task, phase 6).</summary>
    public static async Task<T> RunAsync<T>(
        string connectionString,
        Guid actor,
        Func<InlineEditSession, RelayContext, Task<T>> run,
        int coalesceSeconds = 300,
        IPeopleDirectory? directory = null,
        IPersonsMapper? mapper = null)
    {
        var audit = new AuditContext();
        var currentUser = Substitute.For<ICurrentUserAccessor>();
        currentUser.UserId.Returns(actor);
        var options = new DbContextOptionsBuilder<RelayContext>()
            .UseSqlServer(connectionString, o => o.UseHierarchyId())
            .AddInterceptors(new AuditSaveChangesInterceptor(currentUser, audit))
            .Options;
        await using var ctx = new RelayContext(options);

        var uow = new UnitOfWork(ctx,
            new AssignmentRepository(ctx),
            Substitute.For<IAttachmentsRepository>(),
            new CategoriesRepository(ctx),
            new SectionsRepository(ctx),
            Substitute.For<ICommentsRepo>(),
            new PositionsRepository(ctx),
            new PeopleRepository(ctx, NullLogger<PeopleRepository>.Instance),
            Substitute.For<IReservationsRepository>(),
            new TagRepository(ctx),
            Substitute.For<IDepartmentsRepository>(),
            Substitute.For<INotificationSettingsRepository>(),
            Substitute.For<INotificationRepository>(),
            Substitute.For<IProfilePhotoRepository>());
        var session = new InlineEditSession(uow, currentUser, audit, new AssignmentDomainService(uow),
            directory ?? Substitute.For<IPeopleDirectory>(), mapper ?? Substitute.For<IPersonsMapper>(),
            Options.Create(new EmailNotificationOptions { EditCoalesceSeconds = coalesceSeconds }));
        return await run(session, ctx);
    }
}
