using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Assignments.Queries.CountPrimaryByYear;

public record CountPrimaryByYearQuery(int Year, int DepartmentId) : IRequest<int>;
