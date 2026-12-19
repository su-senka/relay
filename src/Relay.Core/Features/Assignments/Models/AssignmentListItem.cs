using Relay.Core.Domain.Entities;

namespace Relay.Core.Features.Assignments.Models;

public sealed record AssignmentListItem(Assignment Assignment, bool HasChildren);
