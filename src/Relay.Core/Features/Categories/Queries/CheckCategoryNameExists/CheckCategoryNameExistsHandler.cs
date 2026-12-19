using DocumentFormat.OpenXml.Wordprocessing;
using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Categories.Queries.CheckCategoryNameExists;

public class CheckCategoryNameExistsHandler(IUnitOfWork unitOfWork) : IRequestHandler<CheckCategoryNameExistsQuery, bool>
{
    public async Task<bool> Handle(CheckCategoryNameExistsQuery request, CancellationToken cancellationToken)
    {
        return await unitOfWork.CategoriesRepository.NameExistsAsync(request.Name, request.DepartmentId);
    }
}
