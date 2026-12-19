namespace Relay.Core.Features.Assignments.Models;

public sealed record AssignmentSchedule(int Id, int? ParentId, string Code, DateTime DateStarted, DateTime DateOfExpectedCompletion);
