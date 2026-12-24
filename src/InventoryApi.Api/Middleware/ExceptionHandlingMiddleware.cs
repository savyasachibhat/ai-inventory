using System.Net;
using Anthropic.Exceptions;
using FluentValidation;
using InventoryApi.Api.Common.Exceptions;
using Microsoft.AspNetCore.Mvc;

namespace InventoryApi.Api.Middleware;

// One place that turns every error into the same shape (RFC 7807 ProblemDetails), instead of each
// controller deciding its own error format. Callers can always expect the same JSON shape back,
// whether the problem is a bad request, a missing record, or something unexpected.
public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (ValidationException ex)
        {
            await WriteValidationProblem(context, ex);
        }
        catch (NotFoundException ex)
        {
            await WriteProblem(context, HttpStatusCode.NotFound, "Not Found", ex.Message);
        }
        catch (ConflictException ex)
        {
            await WriteProblem(context, HttpStatusCode.Conflict, "Conflict", ex.Message);
        }
        catch (AnthropicApiException ex)
        {
            // Milestone 6 (AI portfolio) - same mapping as 01-knowledge-agent's dedicated
            // AnthropicExceptionHandler, folded into this project's existing middleware
            // instead of introducing the newer IExceptionHandler pattern just for one case.
            var status = ex switch
            {
                AnthropicUnauthorizedException => HttpStatusCode.BadGateway,
                AnthropicRateLimitException => HttpStatusCode.TooManyRequests,
                Anthropic5xxException => HttpStatusCode.ServiceUnavailable,
                _ => HttpStatusCode.BadGateway,
            };

            var title = ex switch
            {
                AnthropicUnauthorizedException => "Anthropic rejected the request's API key",
                AnthropicRateLimitException => "Rate limited by Anthropic - back off and retry",
                Anthropic5xxException => "Anthropic is temporarily unavailable",
                _ => "The call to Anthropic's API failed",
            };

            await WriteProblem(context, status, title, ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception while processing {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteProblem(context, HttpStatusCode.InternalServerError, "Something went wrong",
                "An unexpected error happened. Please try again, and contact support if it keeps happening.");
        }
    }

    private static async Task WriteValidationProblem(HttpContext context, ValidationException ex)
    {
        var errors = ex.Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

        var problem = new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "One or more fields are invalid",
        };

        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(problem);
    }

    private static async Task WriteProblem(HttpContext context, HttpStatusCode status, string title, string detail)
    {
        var problem = new ProblemDetails
        {
            Status = (int)status,
            Title = title,
            Detail = detail,
        };

        context.Response.StatusCode = (int)status;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsJsonAsync(problem);
    }
}
