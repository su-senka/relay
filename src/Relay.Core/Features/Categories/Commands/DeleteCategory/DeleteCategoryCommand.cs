using FluentValidation;
using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Exceptions;

namespace Relay.Core.Features.Categories.Commands.DeleteCategory;

public record DeleteCategoryCommand(int Id) : IRequest;

public class DeleteCategoryCommandValidator : AbstractValidator<DeleteCategoryCommand>
{
    public DeleteCategoryCommandValidator() => RuleFor(x => x.Id).GreaterThan(0).WithMessage("Id must be greater than 0");
}

public class DeleteCategoryHandler(IUnitOfWork unitOfWork) : IRequestHandler<DeleteCategoryCommand>
{
    public async Task Handle(DeleteCategoryCommand request, CancellationToken cancellationToken)
    {
        var category = await unitOfWork.CategoriesRepository.GetByIdAsync(request.Id);
        if (await unitOfWork.CategoriesRepository.AnyAssignmentsAsync(request.Id))
            throw new LookupInUseException($"Category {request.Id} is used by tasks and cannot be deleted.");

        await unitOfWork.CategoriesRepository.DeleteAsync(category);
    }
}
