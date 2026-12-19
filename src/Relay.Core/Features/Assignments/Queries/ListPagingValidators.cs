using FluentValidation;
using Relay.Core.Common;
using Relay.Core.Features.Assignments.Queries.ListAssignments;
using Relay.Core.Features.Assignments.Queries.ListAssignmentsTree;
using Relay.Core.Features.Assignments.Queries.ListPersonalAssignments;

namespace Relay.Core.Features.Assignments.Queries;

// The paging of the four list queries is bounded (PERF-04): a negative skip or a take of 0 is a SQL error
// or a division by zero, and a huge take reads the whole table.
public sealed class ListAssignmentsQueryValidator : AbstractValidator<ListAssignmentsQuery>
{
    public ListAssignmentsQueryValidator() => ListPaging.Apply(this, q => (q.Request.Skip, q.Request.Take));
}

public sealed class ListAssignmentsTreeQueryValidator : AbstractValidator<ListAssignmentsTreeQuery>
{
    public ListAssignmentsTreeQueryValidator() => ListPaging.Apply(this, q => (q.Request.Skip, q.Request.Take));
}

public sealed class ListPersonalAssignmentsQueryValidator : AbstractValidator<ListPersonalAssignmentsQuery>
{
    public ListPersonalAssignmentsQueryValidator() => ListPaging.Apply(this, q => (q.Request.Skip, q.Request.Take));
}

public sealed class ListPersonalAssignmentsTreeQueryValidator : AbstractValidator<ListPersonalAssignmentsTreeQuery>
{
    public ListPersonalAssignmentsTreeQueryValidator() => ListPaging.Apply(this, q => (q.Request.Skip, q.Request.Take));
}
