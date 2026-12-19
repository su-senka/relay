using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Features.Assignments.Contracts.Queries.LateAssignments;

namespace Relay.Core.Features.Assignments.Queries.ExportLateAssignments;

public record ExportLateAssignmentsQuery(LateAssignmentsRequest Filters) : IRequest<FileStreamResult>;
