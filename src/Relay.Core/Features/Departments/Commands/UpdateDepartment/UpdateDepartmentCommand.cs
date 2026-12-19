using FluentValidation;
using Relay.Core.Common.Messaging;
using Microsoft.Extensions.Logging;
using Relay.Core.Contracts.Persistence;

namespace Relay.Core.Features.Departments.Commands.UpdateDepartment;

/// <summary>
/// Renames a department and sets its admins in one save, from the Departments dialog (
/// step 5). The code is not here on purpose: it is the AD department people sign in with and the
/// first part of every task number.
/// </summary>
public record UpdateDepartmentCommand(int DepartmentId, string DepartmentName, string Abbreviation, IReadOnlyList<string> AdminGuids) : IRequest;

public record UpdateDepartmentRequest(string DepartmentName, string Abbreviation, IReadOnlyList<string> AdminGuids);

public class UpdateDepartmentCommandValidator : AbstractValidator<UpdateDepartmentCommand>
{
    public UpdateDepartmentCommandValidator()
    {
        RuleFor(x => x.DepartmentId).GreaterThan(0);
        RuleFor(x => x.DepartmentName).NotEmpty().Must(x => !string.IsNullOrWhiteSpace(x));
        RuleFor(x => x.Abbreviation).NotEmpty().Must(x => !string.IsNullOrWhiteSpace(x));
        RuleFor(x => x.AdminGuids).NotNull();
        RuleForEach(x => x.AdminGuids).Must(g => Guid.TryParse(g, out _)).WithMessage("Each admin must be a GUID");
    }
}

public class UpdateDepartmentHandler(IUnitOfWork unitOfWork, ILogger<UpdateDepartmentHandler> logger) : IRequestHandler<UpdateDepartmentCommand>
{
    public async Task Handle(UpdateDepartmentCommand request, CancellationToken cancellationToken)
    {
        var department = await unitOfWork.DepartmentRepository.GetByIdAsync(request.DepartmentId);
        var wanted = request.AdminGuids.Select(Guid.Parse).ToHashSet();

        var removed = department.Admins.Where(a => !wanted.Contains(a.GUID)).ToList();
        foreach (var admin in removed)
            department.Admins.Remove(admin);

        var added = wanted.Where(g => department.Admins.All(a => a.GUID != g)).ToList();
        foreach (var guid in added)
        {
            await unitOfWork.PeopleRepository.TryCreateAsync(guid.ToString());
            department.Admins.Add(await unitOfWork.PeopleRepository.GetByGuidAsync(guid));
        }

        department.DepartmentName = request.DepartmentName.Trim();
        department.Abbreviation = request.Abbreviation.Trim();
        await unitOfWork.DepartmentRepository.UpdateAsync(department);

        logger.LogInformation("Department {DepartmentId} updated: admins added {Added}, removed {Removed}",
            department.Id, added, removed.Select(a => a.GUID));
    }
}
