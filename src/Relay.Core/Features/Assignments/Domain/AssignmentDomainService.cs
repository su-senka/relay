using System.Text;
using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Helpers;

namespace Relay.Core.Features.Assignments.Domain;

public class AssignmentDomainService(IUnitOfWork unitOfWork) : IAssignmentDomainService
{
    public async Task BuildHierarchyPathAsync(Assignment assignment, int? parentId)
    {
        if (parentId != null)
        {
            var parent = await unitOfWork.AssignmentRepository.GetByIdAsync(parentId.Value);
            var lastChild = await unitOfWork.AssignmentRepository.GetLastChildByIdAsync(parentId.Value);
            assignment.AssignHierarchyPath(parent.HierarchyPath.GetDescendant(lastChild?.HierarchyPath));
        }
        else
        {
            var lastRootChild = await unitOfWork.AssignmentRepository.GetLastRootDirectDescendantAsync();
            assignment.AssignHierarchyPath(HierarchyId.GetRoot().GetDescendant(lastRootChild?.HierarchyPath));
        }
    }

    public async Task GenerateCodeAsync(Assignment assignment, int primaryDepartmentId, string? reservedNumberGuid = null, string? customCode = null)
    {
        if (!string.IsNullOrWhiteSpace(customCode))
        {
            assignment.AssignCode(customCode);
            return;
        }

        if (assignment.ParentId is not null)
        {
            var superior = await unitOfWork.AssignmentRepository.GetByIdAsync(assignment.ParentId.Value);
            var subordinatesCount = await unitOfWork.AssignmentRepository.CountSubordinates(assignment.ParentId.Value);
            var number = (subordinatesCount + 1).ToString().PadLeft(3, '0');
            assignment.AssignCode($"{superior.Code} {number}");
            return;
        }

        var nextAssNumber = reservedNumberGuid != null
            ? (await unitOfWork.ReservationsRepository.GetReservationByGuidAsync(Guid.Parse(reservedNumberGuid))).Number
            : await unitOfWork.AssignmentRepository.GetFirstUnusedPrimaryNumberAsync(assignment.Year, primaryDepartmentId);

        var department = await unitOfWork.DepartmentRepository.GetByIdAsync(primaryDepartmentId);
        var yy = assignment.Year.ToString()[^2..];
        var nnn = nextAssNumber.ToString().PadLeft(3, '0');
        assignment.AssignCode($"{department.Code} {yy} {nnn}");
    }

    public async Task RecomputeAncestorProgressAsync(HierarchyId hierarchyPath)
    {
        var ancestors = await unitOfWork.AssignmentRepository.FindAllAncestorsTrackedAsync(hierarchyPath);

        foreach (var ancestor in ancestors)
        {
            var childPercents = await unitOfWork.AssignmentRepository.GetDirectChildPercentsAsync(ancestor.Id);
            var newPercent = AssignmentProgressCalculator.CalculatePercentFinished(childPercents);

            if (ancestor.PercentFinished != newPercent)
            {
                ancestor.SetProgress(newPercent, isSystemGenerated: true);
            }
        }

        await unitOfWork.AssignmentRepository.SaveChangesAsync();
    }
}
