using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Categories.Models;

namespace Relay.Core.Features.Categories.Commands.UpdateCategory;

public class UpdateCategoryHandler(IUnitOfWork unitOfWork) : IRequestHandler<UpdateCategoryCommand, Nothing>
{
    public async Task<Nothing> Handle(UpdateCategoryCommand request, CancellationToken cancellationToken)
    {
        var bo = new CategoryBo
        {
            Id = request.Id,
            Name = request.Name
        };

        var ctr = await unitOfWork.CategoriesRepository.GetByIdAsync(bo.Id);
        ctr.Name = bo.Name;
        await unitOfWork.CategoriesRepository.UpdateAsync(ctr);

        return Nothing.Value;
    }
}
