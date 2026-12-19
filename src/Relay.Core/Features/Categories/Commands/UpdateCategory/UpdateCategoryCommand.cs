using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Categories.Commands.UpdateCategory;

public record UpdateCategoryCommand(int Id, string Name, int DepartmentId) : IRequest<Nothing>;
