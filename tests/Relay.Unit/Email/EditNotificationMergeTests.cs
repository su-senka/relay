using Shouldly;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Notifications;

namespace Relay.Unit.Email;

/// <summary>Quick edits by one person on one task merge into one e-mail.</summary>
public sealed class EditNotificationMergeTests
{
    private static readonly Guid Actor = Guid.NewGuid();
    private static readonly Guid Avery = Guid.NewGuid();
    private static readonly Guid Pat = Guid.NewGuid();

    private static AssignmentEditedNotification Edit(
        IReadOnlyList<AuditFieldChange>? changes = null,
        IReadOnlyList<PersonRelationChange>? added = null,
        IReadOnlyList<PersonRelationChange>? removed = null,
        string? note = null,
        bool completed = false,
        params string[] fields)
        => new(7, Actor, DateTime.UtcNow, completed, added ?? [], removed ?? [], fields, changes ?? [], note);

    private static AuditFieldChange Field(string field, string? from, string? to, string? fromLabel = null, string? toLabel = null)
        => new() { Field = field, From = from, To = to, FromLabel = fromLabel, ToLabel = toLabel };

    [Fact]
    public void A_field_changed_twice_goes_from_its_first_value_to_its_last()
    {
        var merged = Edit([Field("DateOfExpectedCompletion", "2026-11-20", "2026-11-25")])
            .MergeWith(Edit([Field("DateOfExpectedCompletion", "2026-11-25", "2026-11-30")]));

        var change = merged.Changes.ShouldHaveSingleItem();
        change.From.ShouldBe("2026-11-20");
        change.To.ShouldBe("2026-11-30");
    }

    [Fact]
    public void A_field_changed_back_is_dropped_and_leaves_nothing_to_send()
    {
        var merged = Edit([Field("Name", "Budget", "Budget 2027")], fields: "AssignmentRenamed")
            .MergeWith(Edit([Field("Name", "Budget 2027", "Budget")], fields: "AssignmentRenamed"));

        merged.Changes.ShouldBeEmpty();
        merged.HasContent.ShouldBeFalse();
    }

    [Fact]
    public void Five_changes_of_different_fields_are_all_listed_in_order()
    {
        string[] names = ["Name", "Description", "DateStarted", "DateOfExpectedCompletion", "PercentFinished"];
        var merged = names.Select(n => Edit([Field(n, "a", "b")])).Aggregate((a, b) => a.MergeWith(b));

        merged.Changes!.Select(c => c.Field).ShouldBe(names);
    }

    [Fact]
    public void Labels_follow_their_values()
    {
        var merged = Edit([Field("CategoryId", "1", "2", "Meetings", "Audits")])
            .MergeWith(Edit([Field("CategoryId", "2", "3", "Audits", "Training")]));

        var change = merged.Changes.ShouldHaveSingleItem();
        (change.FromLabel, change.ToLabel).ShouldBe(("Meetings", "Training"));
    }

    [Fact]
    public void People_are_net_of_what_was_undone()
    {
        var annaCoworker = new PersonRelationChange(Avery, Relationship.Coworker);
        var petrInformed = new PersonRelationChange(Pat, Relationship.Informed);

        var merged = Edit(added: [annaCoworker, petrInformed])
            .MergeWith(Edit(removed: [annaCoworker]));

        merged.AddedPeople.ShouldBe([petrInformed]);
        merged.RemovedPeople.ShouldBeEmpty();
    }

    [Fact]
    public void Two_people_added_to_one_role_are_two_changes_and_one_added_and_removed_is_none()
    {
        var merged = Edit([Field("Informed", null, Avery.ToString(), toLabel: "Avery")])
            .MergeWith(Edit([Field("Informed", null, Pat.ToString(), toLabel: "Pat")]))
            .MergeWith(Edit([Field("Informed", Avery.ToString(), null, fromLabel: "Avery")]));

        var change = merged.Changes.ShouldHaveSingleItem();
        (change.From, change.To, change.ToLabel).ShouldBe((null, Pat.ToString(), "Pat"));
    }

    [Fact]
    public void A_section_swapped_for_another_is_both()
    {
        var merged = Edit([Field("Section", null, "B")]).MergeWith(Edit([Field("Section", "A", null)]));

        merged.Changes!.Select(c => (c.From, c.To)).ShouldBe([(null, "B"), ("A", null)]);
    }

    [Fact]
    public void A_person_removed_then_added_back_in_another_role_is_both()
    {
        var asCoworker = new PersonRelationChange(Avery, Relationship.Coworker);
        var asInformed = new PersonRelationChange(Avery, Relationship.Informed);

        var merged = Edit(removed: [asCoworker]).MergeWith(Edit(added: [asInformed]));

        merged.RemovedPeople.ShouldBe([asCoworker]);
        merged.AddedPeople.ShouldBe([asInformed]);
    }

    [Fact]
    public void Notes_are_kept_in_order_and_completion_and_fields_carry_over()
    {
        var merged = Edit(note: "Moved because of a meeting.", fields: "AssignmentRescheduled")
            .MergeWith(Edit(note: "Done.", completed: true, fields: "AssignmentStateChanged"));

        merged.Note.ShouldBe("Moved because of a meeting.\n\nDone.");
        merged.Completed.ShouldBeTrue();
        merged.ChangedFields.ShouldBe(["AssignmentRescheduled", "AssignmentStateChanged"]);
        merged.HasContent.ShouldBeTrue();
    }

    [Fact]
    public void Cascades_the_same_way_add_up()
    {
        var canceled = Edit() with { CascadedCount = 3, CascadeCanceled = true };

        var merged = canceled.MergeWith(Edit() with { CascadedCount = 2, CascadeCanceled = true });

        (merged.CascadedCount, merged.CascadeCanceled).ShouldBe((5, true));
    }

    [Fact]
    public void A_cancel_and_a_restore_offset()
    {
        var canceled = Edit() with { CascadedCount = 3, CascadeCanceled = true };

        canceled.MergeWith(Edit() with { CascadedCount = 3, CascadeCanceled = false }).CascadedCount.ShouldBe(0);
        canceled.MergeWith(Edit() with { CascadedCount = 4, CascadeCanceled = false })
            .ShouldSatisfyAllConditions(m => m.CascadedCount.ShouldBe(1), m => m.CascadeCanceled.ShouldBeFalse());
    }

    [Fact]
    public void Added_by_a_mention_survives_a_merge_only_while_the_person_is_still_added()
    {
        var avery = new PersonRelationChange(Avery, Relationship.Informed);
        var pat = new PersonRelationChange(Pat, Relationship.Informed);

        var merged = (Edit(added: [avery, pat]) with { AddedByMention = [Avery, Pat] })
            .MergeWith(Edit(removed: [pat]));

        merged.AddedByMention.ShouldBe([Avery]);
    }
}
