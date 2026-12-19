using FluentValidation;
using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Features.Assignments.Contracts.Queries.ExportAssignments;
using Relay.Core.Features.Attachments.Models;

namespace Relay.Core.Features.Attachments.Queries.ExportAttachments;

/// <summary>Admin → Attachments as a file: the list's filters and order, no paging.</summary>
public record ExportAttachmentsQuery(AttachmentGridFiltersBo Filters, ExportFormat Format = ExportFormat.Xlsx)
    : IRequest<FileStreamResult>;

public class ExportAttachmentsQueryValidator : AbstractValidator<ExportAttachmentsQuery>
{
    public ExportAttachmentsQueryValidator()
    {
        RuleFor(x => x.Filters).NotNull().WithMessage("Filters must not be null");
        When(x => x.Filters is not null, () =>
        {
            RuleFor(x => x.Filters.Year).InclusiveBetween(1900, 2100).WithMessage("Year must be between 1900 and 2100");
            RuleFor(x => x.Filters.DepartmentId).GreaterThan(0).When(x => x.Filters.DepartmentId.HasValue)
                .WithMessage("DepartmentId must be positive");
        });
    }
}
