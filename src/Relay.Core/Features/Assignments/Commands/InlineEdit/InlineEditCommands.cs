using Relay.Core.Common.Messaging;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Contracts.Commands.InlineEdit;

namespace Relay.Core.Features.Assignments.Commands.InlineEdit;

// The detail page's inline edits. Each answers with the row version
// the save produced. Only the fields named change, and people, tags and sections are added or
// removed one at a time, so two people editing different things never undo each other.

public record PatchAssignmentCommand(int Id, PatchAssignmentRequest Request) : IRequest<byte[]>;

public record AddAssignmentPersonCommand(int Id, Guid PersonGuid, Relationship Role) : IRequest<byte[]>;

public record RemoveAssignmentPersonCommand(int Id, Guid PersonGuid, Relationship Role) : IRequest<byte[]>;

public record SetAssignmentSolverCommand(int Id, Guid PersonGuid) : IRequest<byte[]>;

public record AddAssignmentTagCommand(int Id, string Name) : IRequest<byte[]>;

public record RemoveAssignmentTagCommand(int Id, int TagId) : IRequest<byte[]>;

public record AddAssignmentSectionCommand(int Id, int SectionId) : IRequest<byte[]>;

public record RemoveAssignmentSectionCommand(int Id, int SectionId) : IRequest<byte[]>;
