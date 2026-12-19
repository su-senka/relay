using Microsoft.EntityFrameworkCore;
using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Models;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Assignments;

/// <summary>
/// The dashboard's section cards: every number is
/// the task list segment count it links to — the list's visibility, every level, the shared overdue
/// rule — and the cards come in name order.
/// </summary>
public sealed class SectionStatisticsTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Guid _viewer = Guid.NewGuid();
    private int _department, _ops, _brno;
    private int _path;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        var ct = TestContext.Current.CancellationToken;
        await using var ctx = CreateContext();

        var department = new Department { Code = 13, DepartmentName = "Department C", Abbreviation = "C" };
        ctx.Departments.Add(department);
        ctx.People.AddRange(new Person { GUID = _owner }, new Person { GUID = _viewer });
        await ctx.SaveChangesAsync(ct);
        _department = department.Id;

        var ops = new Section { Name = "Service Desk", DepartmentId = department.Id };
        var brno = new Section { Name = "Branch office", DepartmentId = department.Id };
        ctx.Sections.AddRange(ops, brno);
        await ctx.SaveChangesAsync(ct);
        (_ops, _brno) = (ops.Id, brno.Id);

        var future = DateTime.Today.AddDays(30);
        var past = DateTime.Today.AddDays(-5);

        var ongoing = Root(ops, future);
        var overdue = Root(ops, past);
        var completed = Root(ops, future);
        completed.ChangeState(State.Completed, DateTime.Today);
        var canceled = Root(ops, future);
        canceled.ChangeState(State.Canceled, DateTime.Today);
        // Locked by its owner: the viewer can't see it, so it must not count for them.
        var locked = Root(ops, future);
        // Last year's task: not on this year's card.
        var lastYear = Root(ops, future, year: 2025);
        // Moved on to 2026, so it stays in 2025: an open task that was not moved runs into 2026 too.
        lastYear.MarkTransferred();
        var brnoDone = Root(brno, future);
        brnoDone.ChangeState(State.Completed, DateTime.Today);
        ctx.Assignments.AddRange(ongoing, overdue, completed, canceled, locked, lastYear, brnoDone);
        await ctx.SaveChangesAsync(ct);
        locked.Lock(_owner, DateTime.UtcNow);

        // A sub-task counts too: the segments count every level.
        var child = Node(ops, future, $"/{ongoing.HierarchyPath.ToString().Trim('/')}/1/", 2, ongoing.Id, 2026);
        ctx.Assignments.Add(child);
        await ctx.SaveChangesAsync(ct);
    }

    private Assignment Root(Section section, DateTime deadline, int year = 2026)
        => Node(section, deadline, $"/{++_path}/", 1, null, year);

    private Assignment Node(Section section, DateTime deadline, string path, int level, int? parentId, int year)
    {
        var a = Assignment.Create(_owner, $"Task {path}", "", year, level, parentId, null,
            new DateTime(year, 1, 1), deadline, 0, DateTime.UtcNow);
        a.AssignHierarchyPath(HierarchyId.Parse(path));
        a.AssignCode($"{year % 100}{path.Replace("/", "")}");
        a.SetPrimaryDepartment(_department);
        a.AddSection(section);
        return a;
    }

    [Fact]
    public async Task Each_card_number_is_the_segment_count_after_the_click()
    {
        await using var ctx = CreateContext();
        var repo = new AssignmentRepository(ctx);
        var visibility = await repo.LoadVisibilityContextAsync(
            new AssignmentViewer(_viewer, HasDepartmentScope: true), TestContext.Current.CancellationToken);

        var cards = await repo.GetSectionStateCountsAsync(_department, 2026, visibility, TestContext.Current.CancellationToken);

        // Ongoing root + its sub-task, overdue, completed, canceled; not the locked one, not 2025.
        cards[_ops].ShouldBe(new AssignmentStateCounts(Total: 5, Ongoing: 2, InReview: 0, Overdue: 1, Completed: 1, Canceled: 1));
        cards[_brno].ShouldBe(new AssignmentStateCounts(Total: 1, Ongoing: 0, InReview: 0, Overdue: 0, Completed: 1, Canceled: 0));

        // The promise itself: the task list segments with the section filter say the same. The card
        // links open the task list with "Search sub-tasks" on, since the card counts every level.
        var segments = await repo.GetStateCountsAsync(
            new AssignmentGridFilters { DepartmentId = _department, Year = 2026, Skip = 0, Take = 100, Sections = [_ops], IncludeSubAssignments = true },
            visibility, TestContext.Current.CancellationToken);
        segments.ShouldBe(cards[_ops]);
    }

    [Fact]
    public async Task Cards_come_in_name_order()
    {
        await using var ctx = CreateContext();
        var sections = await new SectionsRepository(ctx).GetSectionStatisticsAsync(
            new Relay.Core.Features.Sections.Models.GetSectionStatisticsFilter { DepartmentId = _department, Year = 2026, ReturnAllSections = true });

        sections.Select(c => c.Name).ShouldBe(["Branch office", "Service Desk"]);
    }
}
