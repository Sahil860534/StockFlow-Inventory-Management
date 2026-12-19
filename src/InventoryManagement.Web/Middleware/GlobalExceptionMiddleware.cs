using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace InventoryManagement.Web.Middleware;

/// <summary>
/// Catches unhandled exceptions at the top of the pipeline, logs them with correlation ID,
/// and returns RFC 7807 ProblemDetails JSON for API requests or a friendly error page for MVC.
/// </summary>
public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly IHostEnvironment _env;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger,
        IHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            var correlationId = context.Items[CorrelationAndTimingMiddleware.CorrelationHeader]?.ToString()
                ?? context.TraceIdentifier;

            _logger.LogError(ex, "Unhandled exception processing {Method} {Path} (CID: {CorrelationId})",
                context.Request.Method, context.Request.Path, correlationId);

            if (context.Response.HasStarted)
                throw;

            if (context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.Clear();
                context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
                context.Response.ContentType = "application/problem+json";

                var problem = new ProblemDetails
                {
                    Status = context.Response.StatusCode,
                    Title = "An unexpected server error occurred.",
                    Detail = _env.IsDevelopment() ? ex.Message : "Please retry or contact an administrator with the correlation ID.",
                    Instance = context.Request.Path
                };
                problem.Extensions["correlationId"] = correlationId;

                await context.Response.WriteAsync(JsonSerializer.Serialize(problem));
                return;
            }

            context.Response.Redirect($"/Home/Error?cid={Uri.EscapeDataString(correlationId)}");
        }
    }
}
