using ServiceBusDemo.Messaging.Observability;

namespace Api.Publisher.Observability;

/// <summary>
/// Lê ou gera X-Correlation-Id e coloca no HttpContext para uso nos handlers e logs.
/// </summary>
public sealed class CorrelationIdMiddleware
{
    private readonly RequestDelegate _next;

    public CorrelationIdMiddleware(RequestDelegate next) => _next = next;

    public Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Headers.TryGetValue(CorrelationId.HeaderName, out var value) ||
            string.IsNullOrWhiteSpace(value))
            value = Guid.NewGuid().ToString("N");

        context.Response.Headers.Append(CorrelationId.HeaderName, value!);
        context.Items[CorrelationId.PropertyName] = value!.ToString();
        return _next(context);
    }
}
