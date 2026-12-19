using Shouldly;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Models;

namespace Relay.Unit.Authorization;

public sealed class SubTaskCreationPolicyTests
{
    private static readonly Guid Caller = Guid.NewGuid();

    private const string Default = "Create sub-task";
    private const string NoPermission = "Can't create a sub-task: you don't have permission";
    private const string ParentNotOngoing = "Can't create a sub-task: the parent task isn't Ongoing";
    private const string SelfNotOngoing = "Can't create a sub-task: the task isn't Ongoing";

    private static AssignmentHierarchyNode Build(bool parentOngoing, bool ongoing, bool callerIsParticipant)
    {
        var assignment = new AssignmentHierarchyNode
        {
            ParentId = 1,
            ParentState = parentOngoing ? State.Ongoing : State.Completed,
            State = ongoing ? State.Ongoing : State.Completed,
            AssignmentPeople = [],
        };

        if (callerIsParticipant)
            assignment.AssignmentPeople.Add(new AssignmentPerson { PersonGuid = Caller, Relationship = Relationship.Coworker });

        return assignment;
    }

    [Fact]
    public void AllThreeTrue_CanCreate_WithDefaultTooltip()
    {
        var (canCreate, tooltip) = SubTaskCreationPolicy.Evaluate(Build(true, true, true), Caller);

        canCreate.ShouldBeTrue();
        tooltip.ShouldBe(Default);
    }

    [Fact]
    public void Participant_ButParentNotOngoing_CannotCreate()
    {
        var (canCreate, tooltip) = SubTaskCreationPolicy.Evaluate(Build(parentOngoing: false, ongoing: true, callerIsParticipant: true), Caller);

        canCreate.ShouldBeFalse();
        tooltip.ShouldBe(ParentNotOngoing);
    }

    [Fact]
    public void Participant_ButSelfNotOngoing_CannotCreate()
    {
        var (canCreate, tooltip) = SubTaskCreationPolicy.Evaluate(Build(parentOngoing: true, ongoing: false, callerIsParticipant: true), Caller);

        canCreate.ShouldBeFalse();
        tooltip.ShouldBe(SelfNotOngoing);
    }

    [Fact]
    public void NotParticipant_AllOngoing_DeniedWithPermissionTooltip()
    {
        var (canCreate, tooltip) = SubTaskCreationPolicy.Evaluate(Build(parentOngoing: true, ongoing: true, callerIsParticipant: false), Caller);

        canCreate.ShouldBeFalse();
        tooltip.ShouldBe(NoPermission);
    }

    [Fact]
    public void NotParticipant_ParentOngoingSelfNot_PermissionTooltipWins()
    {
        var (canCreate, tooltip) = SubTaskCreationPolicy.Evaluate(Build(parentOngoing: true, ongoing: false, callerIsParticipant: false), Caller);

        canCreate.ShouldBeFalse();
        tooltip.ShouldBe(NoPermission);
    }

    [Fact]
    public void NotParticipant_NothingOngoing_PermissionTooltip()
    {
        var (canCreate, tooltip) = SubTaskCreationPolicy.Evaluate(Build(parentOngoing: false, ongoing: false, callerIsParticipant: false), Caller);

        canCreate.ShouldBeFalse();
        tooltip.ShouldBe(NoPermission);
    }

    [Fact]
    public void RootAssignment_TreatedAsParentOngoing()
    {
        var root = new AssignmentHierarchyNode
        {
            ParentId = null,
            ParentState = null,
            State = State.Ongoing,
            AssignmentPeople = [new AssignmentPerson { PersonGuid = Caller, Relationship = Relationship.Solver }],
        };

        SubTaskCreationPolicy.Evaluate(root, Caller).CanCreate.ShouldBeTrue();
    }

    [Fact]
    public void Responsible_CountsAsParticipant()
    {
        var assignment = new AssignmentHierarchyNode
        {
            ParentId = 1,
            ParentState = State.Ongoing,
            State = State.Ongoing,
            AssignmentPeople = [],
            ResponsibleGuid = Caller,
        };

        SubTaskCreationPolicy.Evaluate(assignment, Caller).CanCreate.ShouldBeTrue();
    }

    [Fact]
    public void UnrelatedResponsible_DoesNotGrant()
    {
        var assignment = new AssignmentHierarchyNode
        {
            ParentId = 1,
            ParentState = State.Ongoing,
            State = State.Ongoing,
            AssignmentPeople = [],
            ResponsibleGuid = Guid.NewGuid(),
        };

        SubTaskCreationPolicy.Evaluate(assignment, Caller).CanCreate.ShouldBeFalse();
    }
}
