using Relay.Core.Common.Messaging;
using Relay.Core.Features.Categories.Contracts.Commands.AddCategory;

namespace Relay.Core.Features.Categories.Commands.AddCategory;

public record AddCategoryCommand(string Name, int DepartmentId) : IRequest<Nothing>;
