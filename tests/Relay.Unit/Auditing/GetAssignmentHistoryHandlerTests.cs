using Microsoft.Extensions.Caching.Memory;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using Relay.Core.Common;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Auditing.Queries.GetAssignmentHistory;
using Relay.Core.Features.Persons.Mapping;

namespace Relay.Unit.Auditing;

/// <summary>
/// The history follows the detail's visibility rule: a hidden (locked) or missing assignment is a
/// 404 and its change log is never read. Who may see what is pinned in LockedAssignmentVisibilityTests.
/// </summary>
public sealed class GetAssignmentHistoryHandlerTests
{
    private readonly IAssignmentVisibilityResolver _visibility = Substitute.For<IAssignmentVisibilityResolver>();
    private readonly IAssignmentHistoryService _history = Substitute.For<IAssignmentHistoryService>();
    private readonly IPeopleDirectory _ldap = Substitute.For<IPeopleDirectory>();

    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    private GetAssignmentHistoryHandler CreateSut() => new(
        _visibility, _unitOfWork, _history, _ldap, new PersonsMapper(),
        new MemoryCache(new MemoryCacheOptions()));

    [Fact]
    public async Task HiddenOrMissingAssignment_Is404_AndTheLogIsNeverRead()
    {
        _visibility.EnsureVisibleAsync(7, Arg.Any<CancellationToken>()).ThrowsAsync(new KeyNotFoundException());

        await Should.ThrowAsync<KeyNotFoundException>(
            () => CreateSut().Handle(new GetAssignmentHistoryQuery(7, 365, 50), TestContext.Current.CancellationToken));

        await _history.DidNotReceiveWithAnyArgs().GetChangeLogAsync(default);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task VisibleAssignment_ReadsTheLog_LeavingOutAttachmentsWhenAsked(bool includeAttachments)
    {
        _history.GetChangeLogAsync(7, Arg.Any<DateTime?>(), Arg.Any<int?>(),
                Arg.Any<IReadOnlyCollection<AssignmentChangeKind>?>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var response = await CreateSut().Handle(
            new GetAssignmentHistoryQuery(7, 365, 50, includeAttachments), TestContext.Current.CancellationToken);

        response.Entries.ShouldBeEmpty();
        await _visibility.Received(1).EnsureVisibleAsync(7, Arg.Any<CancellationToken>());
        await _history.Received(1).GetChangeLogAsync(7, Arg.Any<DateTime?>(), 51,
            includeAttachments
                ? null
                : Arg.Is<IReadOnlyCollection<AssignmentChangeKind>>(k =>
                    k.Contains(AssignmentChangeKind.AttachmentAdded) && k.Contains(AssignmentChangeKind.AttachmentRemoved)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task All_ReadsTheWholeLog_WithNoDateOrCountLimit()
    {
        _history.GetChangeLogAsync(7, Arg.Any<DateTime?>(), Arg.Any<int?>(),
                Arg.Any<IReadOnlyCollection<AssignmentChangeKind>?>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var response = await CreateSut().Handle(
            new GetAssignmentHistoryQuery(7, 365, 50, All: true), TestContext.Current.CancellationToken);

        response.HasMore.ShouldBeFalse();
        await _history.Received(1).GetChangeLogAsync(7, null, null, null, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(AssignmentChangeKind.SubAssignmentCreated, false)]
    [InlineData(AssignmentChangeKind.SubAssignmentDeleted, false)]
    [InlineData(AssignmentChangeKind.ProgressChanged, true)]
    public async Task OldSubTaskRows_AreReadAsAPersonsChange(AssignmentChangeKind kind, bool system)
    {
        _ldap.GetPersonAsync(Arg.Any<Guid>()).Returns(new DirectoryPerson { Email = "Not Found" });
        _history.GetChangeLogAsync(7, Arg.Any<DateTime?>(), Arg.Any<int?>(),
                Arg.Any<IReadOnlyCollection<AssignmentChangeKind>?>(), Arg.Any<CancellationToken>())
            .Returns([new AssignmentChangeLogEntry
            {
                AssignmentId = 7, CorrelationId = Guid.NewGuid(), ActorGuid = Guid.NewGuid(),
                OccurredAtUtc = DateTime.UtcNow, Kind = kind, IsSystemGenerated = true,
            }]);

        var entry = (await CreateSut().Handle(
            new GetAssignmentHistoryQuery(7, 365, 50), TestContext.Current.CancellationToken)).Entries.ShouldHaveSingleItem();

        entry.IsSystemGenerated.ShouldBe(system);
        entry.Items.ShouldHaveSingleItem().IsSystemGenerated.ShouldBe(system);
    }

    /// <summary>
    /// A sub-task or ancestor the reader may not open keeps its line but loses its code and name
    ///; the ones they may open stay named.
    /// </summary>
    [Fact]
    public async Task HiddenSubTasksAndAncestors_AreNotNamed()
    {
        _ldap.GetPersonAsync(Arg.Any<Guid>()).Returns(new DirectoryPerson { Email = "Not Found" });
        var correlation = Guid.NewGuid();
        AssignmentChangeLogEntry Row(AssignmentChangeKind kind, string field, string code, string name) => new()
        {
            AssignmentId = 7, CorrelationId = correlation, ActorGuid = Guid.Empty, OccurredAtUtc = DateTime.UtcNow, Kind = kind,
            Fields = [new AuditFieldChange { Field = field, To = code, ToLabel = name }],
        };
        _history.GetChangeLogAsync(7, Arg.Any<DateTime?>(), Arg.Any<int?>(),
                Arg.Any<IReadOnlyCollection<AssignmentChangeKind>?>(), Arg.Any<CancellationToken>())
            .Returns([
                Row(AssignmentChangeKind.SubAssignmentCreated, AuditFieldKeys.SubAssignment, "26 001 01", "Secret"),
                Row(AssignmentChangeKind.SubAssignmentCreated, AuditFieldKeys.SubAssignment, "26 001 02", "Public"),
                Row(AssignmentChangeKind.CanceledByAncestor, AuditFieldKeys.Ancestor, "26 001", "Root"),
            ]);
        _unitOfWork.AssignmentRepository.HiddenRelatedCodesAsync(7, Arg.Any<IReadOnlyCollection<string>>(),
                Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<AssignmentVisibilityContext>())
            .Returns((new HashSet<string> { "26 001 01" }, new HashSet<string> { "26 001" }));

        var fields = (await CreateSut().Handle(new GetAssignmentHistoryQuery(7, 365, 50), TestContext.Current.CancellationToken))
            .Entries.ShouldHaveSingleItem().Items.SelectMany(i => i.Fields).ToList();

        fields.Select(f => (f.To, f.ToLabel)).ShouldBe([
            (null, GetAssignmentHistoryHandler.HiddenSubAssignment),
            ("26 001 02", "Public"),
            (null, GetAssignmentHistoryHandler.HiddenAncestor),
        ]);
    }
}
