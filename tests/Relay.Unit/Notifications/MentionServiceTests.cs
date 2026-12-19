using Hangfire;
using Hangfire.Common;
using NSubstitute;
using Shouldly;
using Relay.Core.Common;
using Relay.Core.Contracts.People;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Mentions;
using Relay.Core.Features.Persons.Mapping;

namespace Relay.Unit.Notifications;

/// <summary>Who a save mentions and who it adds as Informed.</summary>
public sealed class MentionServiceTests
{
    private static readonly Guid Author = Guid.NewGuid();
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly Guid Solver = Guid.NewGuid();
    private static readonly Guid Informed = Guid.NewGuid();
    private static readonly Guid Outsider = Guid.NewGuid();

    private readonly IBackgroundJobClient _jobs = Substitute.For<IBackgroundJobClient>();
    private readonly MentionOutcome _outcome = new();
    private readonly MentionService _service;

    public MentionServiceTests()
    {
        var directory = Substitute.For<IPeopleDirectory>();
        directory.GetPersonAsync(Outsider).Returns(new DirectoryPerson { Guid = Outsider.ToString(), DisplayName = "Alex Reed", Email = "petr@example.com" });
        _service = new MentionService(directory, new PersonsMapper(), _jobs, _outcome);
    }

    private static string Html(params Guid[] people)
        => "<p>" + string.Concat(people.Select(g => $"<span data-ref=\"person\" data-id=\"{g}\">@X</span> ")) + "</p>";

    private static Assignment Task()
    {
        var a = Assignment.Create(Owner, "Task", "", 2026, 1, null, null,
            new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow, responsibleGuid: Owner);
        a.AddParticipant(Solver, Relationship.Solver);
        a.AddParticipant(Informed, Relationship.Informed);
        return a;
    }

    [Fact]
    public void New_mentions_leave_out_the_author_and_those_already_mentioned()
        => _service.NewMentions(Html(Solver), Html(Author, Solver, Outsider, Outsider), Author).ShouldBe([Outsider]);

    [Fact]
    public void A_comment_mentions_everyone_in_it() => _service.NewMentions(null, Html(Solver, Outsider), Author).ShouldBe([Solver, Outsider]);

    [Fact]
    public void Only_people_with_no_role_and_not_the_responsible_are_outsiders()
        => _service.Outsiders(Task(), [Owner, Solver, Informed, Outsider]).ShouldBe([Outsider]);

    [Fact]
    public async Task An_outsider_is_added_as_informed_by_mention_and_named_for_the_toast()
    {
        var a = Task();

        await _service.AddAsInformedAsync(a, [Outsider]);

        a.AssignmentPeople.ShouldContain(p => p.PersonGuid == Outsider && p.Relationship == Relationship.Informed);
        a.DomainEvents.OfType<PersonAssigned>().ShouldHaveSingleItem().ByMention.ShouldBeTrue();
        _outcome.AddedInformed.ShouldBe(["Alex Reed"]);
    }

    [Fact]
    public void Nobody_mentioned_enqueues_no_job()
    {
        _service.EnqueueNotice(7, [], [], Author, MentionSource.Comment);

        _jobs.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public void Somebody_mentioned_enqueues_the_mention()
    {
        _service.EnqueueNotice(7, [Outsider], [Outsider], Author, MentionSource.Comment);

        var job = (Job)_jobs.ReceivedCalls().Single().GetArguments()[0]!;
        job.Method.Name.ShouldBe("NotifyMentionedAsync");
    }
}
