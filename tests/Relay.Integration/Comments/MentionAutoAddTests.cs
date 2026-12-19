using System.Text.Json;
using Hangfire;
using Hangfire.Common;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Shouldly;
using Relay.Core.Common;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Contracts.Commands.InlineEdit;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Comments.Commands.AddComment;
using Relay.Core.Features.Comments.Idempotency;
using Relay.Core.Features.Comments.Mapping;
using Relay.Core.Features.Mentions;
using Relay.Core.Features.Notifications;
using Relay.Core.Features.Persons.Mapping;
using Relay.Infra.Persistence.Repositories;
using Relay.Integration.Infrastructure;

namespace Relay.Integration.Comments;

/// <summary>
/// A mention of someone not on the task adds them as Informed in the same save: from a comment and from the Description; the author learns who; the history records it; the edit notice
/// marks them as added by mention, so they get the Mention instead of "Added to task".
/// </summary>
public sealed class MentionAutoAddTests(DatabaseFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly Guid _avery = Guid.NewGuid();   // the author, Responsible
    private readonly Guid _sol = Guid.NewGuid();    // Solver
    private readonly Guid _pat = Guid.NewGuid();   // not on the task, no Person row yet
    private int _id;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public override async ValueTask InitializeAsync()
    {
        await base.InitializeAsync();
        await using var ctx = CreateContext();

        var department = new Department { Code = 7, DepartmentName = "U", Abbreviation = "U" };
        ctx.Departments.Add(department);
        ctx.People.AddRange(new Person { GUID = _avery }, new Person { GUID = _sol });
        await ctx.SaveChangesAsync(Ct);

        var task = Assignment.Create(_avery, "Task", "", 2026, 0, null, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow, responsibleGuid: _avery);
        task.AssignHierarchyPath(HierarchyId.Parse("/1/"));
        task.AssignCode("7 26 001");
        task.SetPrimaryDepartment(department.Id);
        task.AssignPerson(_sol, Relationship.Solver, "Solver");
        ctx.Assignments.Add(task);
        await ctx.SaveChangesAsync(Ct);
        _id = task.Id;
    }

    private string Mentions(params Guid[] people)
        => "<p>Viz " + string.Concat(people.Select(g => $"<span data-ref=\"person\" data-id=\"{g}\">@X</span> ")) + "</p>";

    private IPeopleDirectory Ldap()
    {
        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(Arg.Any<Guid>()).Returns(ci => new DirectoryPerson
            { Guid = ci.Arg<Guid>().ToString(), DisplayName = ci.Arg<Guid>() == _pat ? "Alex Reed" : "Someone", Email = "x@example.com" });
        return directory;
    }

    private static List<Job> Jobs(IBackgroundJobClient jobs) => jobs.ReceivedCalls()
        .Where(c => c.GetMethodInfo().Name == nameof(IBackgroundJobClient.Create))
        .Select(c => (Job)c.GetArguments()[0]!)
        .ToList();

    private async Task<Assignment> LoadAsync()
    {
        await using var ctx = CreateContext();
        return await ctx.Assignments.Include(a => a.AssignmentPeople).SingleAsync(a => a.Id == _id, Ct);
    }

    private async Task<AssignmentEditedNotification> LastEditNoticeAsync()
    {
        await using var ctx = CreateContext();
        var message = await ctx.Outbox.Where(m => m.Type == AssignmentEditedNotification.MessageType).OrderBy(m => m.Id).LastAsync(Ct);
        return JsonSerializer.Deserialize<AssignmentEditedNotification>(message.Payload, Json)!;
    }

    [Fact]
    public async Task A_comment_mentioning_an_outsider_adds_them_as_informed_and_says_so()
    {
        var jobs = Substitute.For<IBackgroundJobClient>();
        var outcome = new MentionOutcome();

        var response = await InlineEdits.RunAsync(Fixture.ConnectionString, _avery, async (session, ctx) =>
        {
            var uow = Substitute.For<IUnitOfWork>();
            uow.CommentsRepository.Returns(new CommentsRepository(ctx));
            var handler = new AddCommentHandler(new CommentsMapper(), uow, Substitute.For<ICommentIdempotency>(), jobs,
                mentions: new MentionService(Ldap(), new PersonsMapper(), jobs, outcome), session: session, outcome: outcome);
            return await handler.Handle(new AddCommentCommand(_id, Mentions(_pat, _sol, _avery), _avery.ToString()), Ct);
        }, directory: Ldap(), mapper: new PersonsMapper());

        response.AddedInformed.ShouldBe(["Alex Reed"]);
        var task = await LoadAsync();
        task.AssignmentPeople.ShouldContain(p => p.PersonGuid == _pat && p.Relationship == Relationship.Informed);

        (await LastEditNoticeAsync()).AddedByMention.ShouldBe([_pat]);

        var mention = Jobs(jobs).Single(j => j.Method.Name == nameof(IEmailNotificationService.NotifyMentionedAsync));
        ((IEnumerable<Guid>)mention.Args[1]).ShouldBe([_pat, _sol]);
        ((IEnumerable<Guid>)mention.Args[2]).ShouldBe([_pat]);
        var comment = Jobs(jobs).Single(j => j.Method.Name == nameof(IEmailNotificationService.NotifyCommentAddedAsync));
        ((IEnumerable<Guid>)comment.Args[1]).ShouldBe([_pat]);
    }

    [Fact]
    public async Task A_description_edit_adds_only_new_outsiders_and_a_kept_mention_notifies_nobody()
    {
        async Task<List<Job>> PatchAsync(string from, string to)
        {
            var jobs = Substitute.For<IBackgroundJobClient>();
            await InlineEdits.RunAsync(Fixture.ConnectionString, _avery, (session, _) =>
            {
                var actor = Substitute.For<ICurrentUserAccessor>();
                actor.UserId.Returns(_avery);
                var handler = new InlineEditHandler(session, null,
                    new MentionService(Ldap(), new PersonsMapper(), jobs, new MentionOutcome()), actor);
                return handler.Handle(new PatchAssignmentCommand(_id, new PatchAssignmentRequest { Description = new(from, to) }), Ct);
            }, directory: Ldap(), mapper: new PersonsMapper());
            return Jobs(jobs);
        }

        var first = await PatchAsync("", Mentions(_pat));

        (await LoadAsync()).AssignmentPeople.ShouldContain(p => p.PersonGuid == _pat && p.Relationship == Relationship.Informed);
        var mention = first.Single(j => j.Method.Name == nameof(IEmailNotificationService.NotifyMentionedAsync));
        ((MentionSource)mention.Args[4]).ShouldBe(MentionSource.Description);

        var second = await PatchAsync(Mentions(_pat), Mentions(_pat) + "<p>more</p>");

        second.ShouldBeEmpty();
    }
}
