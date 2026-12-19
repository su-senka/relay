using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Categories.Queries.CheckCategoryHasAssignments;

public record CheckCategoryHasAssignmentsQuery(int Id) : IRequest<bool>;

public class CheckCategoryHasAssignmentsHandler(IUnitOfWork unitOfWork) : IRequestHandler<CheckCategoryHasAssignmentsQuery, bool>
{
    public Task<bool> Handle(CheckCategoryHasAssignmentsQuery request, CancellationToken cancellationToken)
        => unitOfWork.CategoriesRepository.AnyAssignmentsAsync(request.Id);
}
