using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Categories.Models;

namespace Relay.Core.Features.Categories.Commands.AddCategory;

public class AddCategoryHandler(IUnitOfWork unitOfWork) : IRequestHandler<AddCategoryCommand, Nothing>
{
    public async Task<Nothing> Handle(AddCategoryCommand request, CancellationToken cancellationToken)
    {
        var bo = new DepartmentCategoryBo
        {
            Name = request.Name,
            DepartmentId = request.DepartmentId
        };

        var category = new Category { Name = bo.Name, DepartmentId = bo.DepartmentId };
        await unitOfWork.CategoriesRepository.AddAsync(category);

        return Nothing.Value;
    }
}
