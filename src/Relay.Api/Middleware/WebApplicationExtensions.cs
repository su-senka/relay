using System.Diagnostics;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Contracts.FileStorage.Exceptions;
using Relay.Core.Extensions;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Attachments.Exceptions;
using Relay.Core.Features.Reservations.Exceptions;

namespace Relay.Api.Middleware;

public static class WebApplicationExtensions
{
    public static void MapGlobalExceptionHandler(this WebApplication webApplication)
    {
        webApplication.Map("/Error", async (HttpContext context, ILoggerFactory loggerFactory) =>
        {
            var errorFeature = context.Features.GetRequiredFeature<IExceptionHandlerFeature>();
            var logger = loggerFactory.CreateLogger("GlobalErrorHandler");
            var exception = errorFeature.Error;

            int statusCode;
            ProblemDetails problemDetails;

            context.Response.ContentType = "application/problem+json";

            var traceId = Activity.Current?.Id ?? context.TraceIdentifier;

            switch (exception)
            {
                case ValidationException validationException:
                    statusCode = StatusCodes.Status400BadRequest;
                    var errors = validationException.Errors
                        .GroupBy(e => e.PropertyName)
                        .ToDictionary(
                            g => g.Key,
                            g => g.Select(e => e.ErrorMessage).ToArray()
                        );

                    problemDetails = new ValidationProblemDetails(errors)
                    {
                        Status = statusCode,
                        Title = "One or more validation errors occurred",
                        Type = "https://tools.ietf.org/html/rfc7231#section-6.5.1",
                        Instance = context.Request.Path
                    };
                    problemDetails.Extensions["traceId"] = traceId;

                    logger.LogWarning(exception, "Validation error occurred");
                    break;

                case KeyNotFoundException:
                case InvalidOperationException when exception.Message.Contains("not found", StringComparison.OrdinalIgnoreCase):
                    statusCode = StatusCodes.Status404NotFound;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "Resource not found",
                        Detail = exception.Message,
                        Type = "https://tools.ietf.org/html/rfc7231#section-6.5.4",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId
                        }
                    };

                    logger.LogWarning(exception, "Resource not found");
                    break;

                case DuplicateAttachmentException:
                    statusCode = StatusCodes.Status409Conflict;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "Conflict",
                        Detail = exception.Message,
                        Type = "https://tools.ietf.org/html/rfc7231#section-6.5.8",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId
                        }
                    };

                    logger.LogWarning(exception, "Conflict occurred");
                    break;

                case AssignmentStorageIntegrityException:
                    statusCode = StatusCodes.Status409Conflict;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "Assignment data integrity conflict",
                        Detail = exception.Message,
                        Type = "https://tools.ietf.org/html/rfc7231#section-6.5.8",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId,
                            ["errorCode"] = "ASSIGNMENT_STORAGE_INTEGRITY_CONFLICT"
                        }
                    };

                    logger.LogWarning(exception, "Assignment storage integrity conflict");
                    break;

                case LookupInUseException:
                    statusCode = StatusCodes.Status409Conflict;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "Can't delete the item",
                        Detail = "Tasks use this item, so it can't be deleted.",
                        Type = "https://tools.ietf.org/html/rfc7231#section-6.5.8",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId,
                            ["errorCode"] = "LOOKUP_IN_USE"
                        }
                    };

                    logger.LogWarning(exception, "Attempted to delete a lookup that tasks use");
                    break;

                case ReservationUsedException:
                    statusCode = StatusCodes.Status409Conflict;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "Can't change the reservation",
                        Detail = "A task already uses the reserved number, so the reservation can't change.",
                        Type = "https://tools.ietf.org/html/rfc7231#section-6.5.8",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId,
                            ["errorCode"] = "RESERVATION_USED"
                        }
                    };

                    logger.LogWarning(exception, "Attempted to change a used reservation");
                    break;

                case ReservedNumberTakenException:
                    statusCode = StatusCodes.Status409Conflict;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "Can't reserve the number",
                        Detail = "A task or another reservation already has this number this year.",
                        Type = "https://tools.ietf.org/html/rfc7231#section-6.5.8",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId,
                            ["errorCode"] = "NUMBER_TAKEN"
                        }
                    };

                    logger.LogWarning(exception, "Attempted to reserve a number that is already taken");
                    break;

                case CannotUnsharePrimaryDepartmentException:
                    statusCode = StatusCodes.Status409Conflict;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "Conflict",
                        Detail = exception.Message,
                        Type = "https://tools.ietf.org/html/rfc7231#section-6.5.8",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId,
                            ["errorCode"] = "CANNOT_UNSHARE_PRIMARY_UNIT"
                        }
                    };

                    logger.LogWarning(exception, "Attempted to unshare the primary department");
                    break;

                case AssignmentConcurrencyException concurrencyException:
                    statusCode = StatusCodes.Status409Conflict;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "Concurrency conflict",
                        Detail = "The assignment was modified by another user while you were editing it. Reload the task and apply your changes again.",
                        Type = "https://tools.ietf.org/html/rfc7231#section-6.5.8",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId,
                            ["errorCode"] = "ASSIGNMENT_CONCURRENCY_CONFLICT"
                        }
                    };

                    logger.LogWarning(concurrencyException, "Optimistic concurrency conflict on assignment {AssignmentId}",
                        concurrencyException.AssignmentId);
                    break;

                case AssignmentFieldConflictException fieldConflict:
                    statusCode = StatusCodes.Status409Conflict;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "Field changed meanwhile",
                        Detail = "Someone changed this field since you started editing it.",
                        Type = "https://tools.ietf.org/html/rfc7231#section-6.5.8",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId,
                            ["errorCode"] = "ASSIGNMENT_FIELD_CONFLICT",
                            ["current"] = fieldConflict.Current,
                        }
                    };

                    logger.LogInformation("Inline edit of assignment {AssignmentId} started from an old value of {Fields}",
                        fieldConflict.AssignmentId, string.Join(", ", fieldConflict.Current.Keys));
                    break;

                case OpenChildrenException openChildrenEx:
                    statusCode = StatusCodes.Status422UnprocessableEntity;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "Can't complete the task",
                        Detail = "A parent task can't be completed until all its sub-tasks are completed or canceled.",
                        Type = "https://tools.ietf.org/html/rfc4918#section-11.2",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId,
                            ["errorCode"] = "OPEN_CHILDREN"
                        }
                    };

                    logger.LogWarning("Attempted to close assignment {AssignmentId} with open sub-tasks",
                        openChildrenEx.AssignmentId);
                    break;

                case AssignmentNumbersExhaustedException exhaustedEx:
                    statusCode = StatusCodes.Status409Conflict;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "No free task number",
                        Detail = $"Department {exhaustedEx.DepartmentCode} has no free task number left for {exhaustedEx.Year} (1–999).",
                        Type = "https://tools.ietf.org/html/rfc7231#section-6.5.8",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId,
                            ["errorCode"] = "NUMBERS_EXHAUSTED"
                        }
                    };

                    logger.LogWarning("Department {DepartmentCode} has no free assignment number in {Year}",
                        exhaustedEx.DepartmentCode, exhaustedEx.Year);
                    break;

                case TransferNotAllowedException transferEx:
                    statusCode = StatusCodes.Status422UnprocessableEntity;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "Can't carry over the task",
                        Detail = transferEx.Message,
                        Type = "https://tools.ietf.org/html/rfc4918#section-11.2",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId,
                            ["errorCode"] = "TRANSFER_NOT_ALLOWED"
                        }
                    };

                    logger.LogWarning("Refused to transfer assignment {AssignmentId}: {Reason}",
                        transferEx.AssignmentId, transferEx.Message);
                    break;

                case AncestorCanceledException ancestorCanceledEx:
                    statusCode = StatusCodes.Status422UnprocessableEntity;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "The parent task is canceled",
                        Detail = "The parent task is canceled.",
                        Type = "https://tools.ietf.org/html/rfc4918#section-11.2",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId,
                            ["errorCode"] = "ANCESTOR_CANCELED"
                        }
                    };

                    logger.LogWarning("Refused a change under a canceled ancestor of assignment {AssignmentId}",
                        ancestorCanceledEx.AssignmentId);
                    break;

                case ParentNotOngoingException parentNotOngoingEx:
                    statusCode = StatusCodes.Status422UnprocessableEntity;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "The parent task isn't ongoing",
                        Detail = "A sub-task can be added or reopened only while its parent task is ongoing.",
                        Type = "https://tools.ietf.org/html/rfc4918#section-11.2",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId,
                            ["errorCode"] = "PARENT_NOT_ONGOING"
                        }
                    };

                    logger.LogWarning("Refused a sub-task change under a parent that is not in progress (assignment {AssignmentId})",
                        parentNotOngoingEx.AssignmentId);
                    break;

                case InvalidReviewTransitionException reviewEx:
                    statusCode = StatusCodes.Status422UnprocessableEntity;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "Invalid review action",
                        Detail = "This review action isn't possible in the task's current state. Reload the task.",
                        Type = "https://tools.ietf.org/html/rfc4918#section-11.2",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId,
                            ["errorCode"] = "INVALID_REVIEW_TRANSITION"
                        }
                    };

                    logger.LogWarning("Invalid review transition on assignment {AssignmentId}: {Action} from {State}",
                        reviewEx.AssignmentId, reviewEx.Action, reviewEx.CurrentState);
                    break;

                case MissingIdentityClaimException:
                    statusCode = StatusCodes.Status401Unauthorized;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "Unauthorized",
                        Detail = "Your identity could not be established from the token. Sign out and sign in again; if the problem persists, contact support.",
                        Type = "https://tools.ietf.org/html/rfc7235#section-3.1",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId
                        }
                    };

                    logger.LogWarning(exception, "Identity claim missing or malformed");
                    break;

                case UnauthorizedAccessException:
                    statusCode = StatusCodes.Status403Forbidden;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "Forbidden",
                        Detail = "You do not have permission to access this resource",
                        Type = "https://tools.ietf.org/html/rfc7231#section-6.5.3",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId
                        }
                    };

                    logger.LogWarning(exception, "Forbidden access attempt");
                    break;

                case MissingCreatorDepartmentException:
                case ParentMissingDepartmentException:
                    statusCode = StatusCodes.Status400BadRequest;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "Bad Request",
                        Detail = exception.Message,
                        Type = "https://tools.ietf.org/html/rfc7231#section-6.5.1",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId
                        }
                    };

                    logger.LogWarning(exception, "Business rule validation failed");
                    break;

                case StorageProvisioningException storageProvisioningEx:
                    statusCode = StatusCodes.Status503ServiceUnavailable;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "Storage provisioning failed",
                        Detail = storageProvisioningEx.Message,
                        Type = "https://tools.ietf.org/html/rfc7231#section-6.6.4",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId,
                            ["errorCode"] = "STORAGE_PROVISIONING_FAILED"
                        }
                    };
                    if (storageProvisioningEx.AssignmentId.HasValue)
                        problemDetails.Extensions["assignmentId"] = storageProvisioningEx.AssignmentId.Value;
                    if (!string.IsNullOrWhiteSpace(storageProvisioningEx.CorrelationId))
                        problemDetails.Extensions["correlationId"] = storageProvisioningEx.CorrelationId;

                    logger.LogWarning(storageProvisioningEx,
                        "Storage provisioning failed for assignment {AssignmentId} (CorrelationId: {CorrelationId}, Folder: {Folder})",
                        storageProvisioningEx.AssignmentId,
                        storageProvisioningEx.CorrelationId,
                        storageProvisioningEx.Folder);
                    break;

                // The browser navigated away or closed the tab: nothing failed, and nobody reads the reply.
                case OperationCanceledException when context.RequestAborted.IsCancellationRequested:
                    statusCode = StatusCodes.Status499ClientClosedRequest;
                    problemDetails = new ProblemDetails { Status = statusCode, Title = "Client closed request" };
                    logger.LogDebug("Request {Path} cancelled by the client", LogSafe.Line(context.Request.Path.Value));
                    break;

                default:
                    statusCode = StatusCodes.Status500InternalServerError;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "An unexpected error occurred",
                        Detail = webApplication.Environment.IsDevelopment() ? exception.Message : "An error occurred while processing your request",
                        Type = "https://tools.ietf.org/html/rfc7231#section-6.6.1",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId
                        }
                    };

                    logger.LogCritical(exception, "Unhandled exception occurred");
                    break;
            }

            context.Response.StatusCode = statusCode;

            // By runtime type: as the declared ProblemDetails, a validation problem loses its errors.
            await context.Response.WriteAsJsonAsync(problemDetails, problemDetails.GetType(),
                options: null, contentType: "application/problem+json");
        });
    }
}
