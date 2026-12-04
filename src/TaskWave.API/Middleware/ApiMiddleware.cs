using System.Diagnostics;
using System.Security.Claims;
using System.Text.Json;
using Serilog.Context;
using TaskWave.Application.Abstractions;
using TaskWave.Application.Common;

namespace TaskWave.API.Middleware;

public sealed class CorrelationMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IAuditContext audit)
    {
        var correlationId = context.Request.Headers["X-Correlation-Id"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(correlationId))
        {
            correlationId = Guid.CreateVersion7().ToString();
        }

        var causationId = context.Request.Headers["X-Causation-Id"].FirstOrDefault();
        var traceId = Activity.Current?.TraceId.ToString();
        audit.CorrelationId = correlationId;
        audit.CausationId = causationId;
        audit.TraceId = traceId;
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
        if (Guid.TryParse(userId, out var parsed))
        {
            audit.UserId = parsed;
        }

        context.Response.Headers["X-Correlation-Id"] = correlationId;
        if (!string.IsNullOrWhiteSpace(traceId))
        {
            context.Response.Headers["X-Trace-Id"] = traceId;
        }

        using (LogContext.PushProperty("CorrelationId", correlationId))
        using (LogContext.PushProperty("TraceId", traceId ?? string.Empty))
        using (LogContext.PushProperty("CausationId", causationId ?? string.Empty))
        {
            await next(context);
        }
    }
}

public sealed class ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception exception)
        {
            var (status, title) = exception switch
            {
                DomainValidationException => (StatusCodes.Status400BadRequest, "Validation failed"),
                UnauthorizedAppException => (StatusCodes.Status401Unauthorized, "Unauthorized"),
                ForbiddenException => (StatusCodes.Status403Forbidden, "Forbidden"),
                NotFoundException => (StatusCodes.Status404NotFound, "Not found"),
                ConflictException => (StatusCodes.Status409Conflict, "Conflict"),
                _ => (StatusCodes.Status500InternalServerError, "Unexpected error")
            };

            if (status == StatusCodes.Status500InternalServerError)
            {
                logger.LogError(exception, "Unhandled exception");
            }

            context.Response.StatusCode = status;
            context.Response.ContentType = "application/problem+json";
            var problem = new
            {
                type = $"https://httpstatuses.com/{status}",
                title,
                status,
                detail = status == StatusCodes.Status500InternalServerError ? "An unexpected error occurred." : exception.Message,
                correlationId = context.Response.Headers["X-Correlation-Id"].ToString()
            };
            await context.Response.WriteAsync(JsonSerializer.Serialize(problem));
        }
    }
}
