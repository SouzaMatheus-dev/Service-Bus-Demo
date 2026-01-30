using Simulator.Infrastructure;
using Simulator.Messaging;
using Simulator.Observability;
using Simulator.Workers;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<InMemoryBus>();
builder.Services.AddSingleton<IIdempotencyStore, InMemoryIdempotencyStore>();
builder.Services.AddControllers();
builder.Services.AddHostedService<BillingProcessor>();
builder.Services.AddHostedService<AuditProcessor>();

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.MapControllers();

app.Run();
