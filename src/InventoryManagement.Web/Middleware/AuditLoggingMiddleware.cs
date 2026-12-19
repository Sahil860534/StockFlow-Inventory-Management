using System.Diagnostics;
using System.Security.Claims;
using InventoryManagement.Web.Data;
using InventoryManagement.Web.Models.Entities;

namespace InventoryManagement.Web.Middleware;

/// <summary>
/// Persists mutating HTTP requests (POST, PUT, PATCH, DELETE) to the AuditLogs table
/// for security accountability and operational tracing.
/// </summary>
public class AuditLoggingMiddleware
{
    private static readonly HashSet<string> AuditedMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post,
        HttpMethods.Put,
        HttpMethods.Patch,
        HttpMethods.Delete
    };

    private readonly RequestDelegate _next;
    private readonly ILogger<AuditLoggingMiddleware> _logger;

    public AuditLoggingMiddleware(RequestDelegate next, ILogger<AuditLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, AppDbContext db)
    {
        if (!AuditedMethods.Contains(context.Request.Method))
        {
            await _next(context);
            return;
        }

        var sw = Stopwatch.StartNew();
        await _next(context);
        sw.Stop();

        try
        {
            var userIdStr = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            int? userId = int.TryParse(userIdStr, out var parsed) ? parsed : null;

            var log = new AuditLog
            {
                CorrelationId = context.Items[CorrelationAndTimingMiddleware.CorrelationHeader]?.ToString()
                    ?? context.TraceIdentifier,
                UserId = userId,
                UserEmail = context.User.FindFirstValue(ClaimTypes.Email) ?? "anonymous",
                UserRole = context.User.FindFirstValue(ClaimTypes.Role) ?? "Anonymous",
                HttpMethod = context.Request.Method,
                Path = context.Request.Path.Value ?? "/",
                StatusCode = context.Response.StatusCode,
                DurationMs = sw.ElapsedMilliseconds,
                IpAddress = context.Connection.RemoteIpAddress?.ToString(),
                Summary = $"{context.Request.Method} {context.Request.Path} -> HTTP {context.Response.StatusCode}",
                CreatedAt = DateTime.UtcNow
            };

            db.AuditLogs.Add(log);
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            // Never fail the user's request if audit logging hits a transient error
            _logger.LogWarning(ex, "Failed to persist audit log entry for {Path}", context.Request.Path);
        }
    }
}
