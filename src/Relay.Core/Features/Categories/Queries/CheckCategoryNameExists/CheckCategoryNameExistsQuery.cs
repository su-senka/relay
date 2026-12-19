using Relay.Core.Common.Messaging;
using Relay.Core.Features.Categories.Contracts.Queries.CheckCategoryNameExists;

namespace Relay.Core.Features.Categories.Queries.CheckCategoryNameExists;

public record CheckCategoryNameExistsQuery(string Name, int DepartmentId) : IRequest<bool>;
