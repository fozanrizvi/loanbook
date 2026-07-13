using Loanbook.Api.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Loanbook.Api.Common;

/// <summary>
/// Maps domain exceptions to ProblemDetails. Anything unrecognized falls through
/// to the framework's default 500 so internals never leak.
/// </summary>
public sealed class DomainExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        (int status, string title) = exception switch
        {
            // Thrown by minimal-API body binding when ThrowOnBadRequest is on (Development);
            // covers malformed JSON, unknown rate discriminators, and invalid enum values.
            BadHttpRequestException bad => (bad.StatusCode, "Invalid request body"),
            MissingFixingException => (StatusCodes.Status422UnprocessableEntity, "Missing benchmark fixing"),
            InvalidOperationException => (StatusCodes.Status409Conflict, "Facility state conflict"),
            ArgumentException => (StatusCodes.Status400BadRequest, "Invalid request"),
            _ => (0, ""),
        };

        if (status == 0)
            return false;

        httpContext.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = status,
                Title = title,
                Detail = exception.Message,
            },
        });
    }
}
