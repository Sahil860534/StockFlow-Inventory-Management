using System.Diagnostics;

namespace InventoryManagement.Web.Middleware;

/// <summary>
/// Attaches a unique correlation ID to every request and measures execution duration
/// using a Stopwatch, returning X-Correlation-ID and X-Response-Time-Ms headers.
/// </summary>
public class CorrelationAndTimingMiddleware
{
    public const string CorrelationHeader = "X-Correlation-ID";
    private const string ResponseTimeHeader = "X-Response-Time-Ms";

    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationAndTimingMiddleware> _logger;

    public CorrelationAndTimingMiddleware(RequestDelegate next, ILogger<CorrelationAndTimingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers.TryGetValue(CorrelationHeader, out var incoming)
            && !string.IsNullOrWhiteSpace(incoming)
            && incoming.ToString().Length <= 64
                ? incoming.ToString()
                : Guid.NewGuid().ToString("N")[..16];

        context.TraceIdentifier = correlationId;
        context.Items[CorrelationHeader] = correlationId;

        var sw = Stopwatch.StartNew();

        context.Response.OnStarting(() =>
        {
            sw.Stop();
            context.Response.Headers[CorrelationHeader] = correlationId;
            context.Response.Headers[ResponseTimeHeader] = sw.ElapsedMilliseconds.ToString();
            return Task.CompletedTask;
        });

        using (_logger.BeginScope(new Dictionary<string, object> { ["CorrelationId"] = correlationId }))
        {
            await _next(context);
        }

        sw.Stop();
        if (!context.Request.Path.StartsWithSegments("/css")
            && !context.Request.Path.StartsWithSegments("/js")
            && !context.Request.Path.StartsWithSegments("/lib"))
        {
            _logger.LogInformation(
                "{Method} {Path} responded {StatusCode} in {ElapsedMs}ms (CID: {CorrelationId})",
                context.Request.Method,
                context.Request.Path,
                context.Response.StatusCode,
                sw.ElapsedMilliseconds,
                correlationId);
        }
    }
}
