using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Validation;

namespace Relay.Unit.Domain;

/// <summary>DATA-06: one person counts once per role.</summary>
public sealed class AssignmentParticipantTests
{
    private static Assignment New() => Assignment.Create(
        Guid.NewGuid(), "A", "", 2026, 1, null, null,
        new DateTime(2026, 1, 1), new DateTime(2026, 12, 31), 0, DateTime.UtcNow);

    [Fact]
    public void Adding_the_same_person_in_the_same_role_twice_leaves_one_row()
    {
        var a = New();
        var person = Guid.NewGuid();

        a.AddParticipant(person, Relationship.Solver);
        a.AddParticipant(person, Relationship.Solver);

        a.AssignmentPeople.Count(p => p.PersonGuid == person).ShouldBe(1);
    }

    [Fact]
    public void Assigning_a_person_already_in_the_role_raises_nothing_more()
    {
        var a = New();
        var person = Guid.NewGuid();
        a.AssignPerson(person, Relationship.Coworker, "X");
        var events = a.DomainEvents.Count;

        a.AssignPerson(person, Relationship.Coworker, "X");

        a.DomainEvents.Count.ShouldBe(events);
        a.AssignmentPeople.Count.ShouldBe(1);
    }

    [Fact]
    public void DistinctGuids_treats_letter_case_as_the_same_person_and_skips_non_guids()
    {
        var g = Guid.NewGuid();

        AssignmentRules.DistinctGuids([g.ToString().ToLowerInvariant(), g.ToString().ToUpperInvariant(), "nope"])
            .ShouldBe([g]);
        AssignmentRules.RolesAreDisjoint([g.ToString("D").ToUpperInvariant()], [g.ToString()]).ShouldBeFalse();
    }
}
