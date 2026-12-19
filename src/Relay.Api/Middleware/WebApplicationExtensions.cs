using System.Diagnostics;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Relay.Core.Contracts.FileStorage.Exceptions;
using Relay.Core.Extensions;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Attachments.Exceptions;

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

                case OpenChildrenException openChildrenEx:
                    statusCode = StatusCodes.Status422UnprocessableEntity;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "The assignment cannot be closed",
                        Detail = "A parent assignment cannot be closed while any of its sub-assignments is still open.",
                        Type = "https://tools.ietf.org/html/rfc4918#section-11.2",
                        Instance = context.Request.Path,
                        Extensions =
                        {
                            ["traceId"] = traceId,
                            ["errorCode"] = "OPEN_CHILDREN"
                        }
                    };

                    logger.LogWarning("Attempted to close assignment {AssignmentId} with open subordinate tasks",
                        openChildrenEx.AssignmentId);
                    break;

                case InvalidReviewTransitionException reviewEx:
                    statusCode = StatusCodes.Status422UnprocessableEntity;
                    problemDetails = new ProblemDetails
                    {
                        Status = statusCode,
                        Title = "Invalid review action",
                        Detail = "This review action is not possible in the assignment's current state. Reload the assignment.",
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

            await context.Response.WriteAsJsonAsync(problemDetails);
        });
    }
}
