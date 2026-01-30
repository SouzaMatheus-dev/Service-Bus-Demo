namespace Simulator.Observability;

internal static class CorrelationIdConstants
{
    public const string HeaderName = "X-Correlation-Id";
    public const string ItemKey = "CorrelationId";
}

public sealed class CorrelationIdMiddleware
{
    private readonly RequestDelegate _next;

    public CorrelationIdMiddleware(RequestDelegate next) => _next = next;

    public Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Headers.TryGetValue(CorrelationIdConstants.HeaderName, out var value) ||
            string.IsNullOrWhiteSpace(value))
            value = Guid.NewGuid().ToString("N");

        context.Response.Headers.Append(CorrelationIdConstants.HeaderName, value!);
        context.Items[CorrelationIdConstants.ItemKey] = value!.ToString();
        return _next(context);
    }
}
