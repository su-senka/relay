using Relay.Core.Common.Messaging;
using Relay.Core.Features.Categories.Contracts;

namespace Relay.Core.Features.Categories.Queries.GetAllCategories;

public record GetAllCategoriesQuery(int DepartmentId) : IRequest<IReadOnlyList<CategoryResponse>>;
