using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Categories.Models;
using Relay.Core.Features.Categories.Contracts;

namespace Relay.Core.Features.Categories.Queries.GetAllCategories;

public class GetAllCategoriesHandler(IUnitOfWork unitOfWork) : IRequestHandler<GetAllCategoriesQuery, IReadOnlyList<CategoryResponse>>
{
    public async Task<IReadOnlyList<CategoryResponse>> Handle(GetAllCategoriesQuery request, CancellationToken cancellationToken)
    {
        var entities = await unitOfWork.CategoriesRepository.GetAllCategoriesAsync(request.DepartmentId);
        var categoryBOs = entities.Select(x => new CategoryBo { Id = x.Id, Name = x.Name, TotalAssignments = x.TotalAssignments });

        var categories = categoryBOs.Select(bo => new CategoryResponse
        {
            Id = bo.Id,
            Name = bo.Name,
            DepartmentId = request.DepartmentId,
            TotalAssignments = bo.TotalAssignments
        }).ToList();

        return categories;
    }
}
