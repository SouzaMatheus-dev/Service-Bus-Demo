using Api.Publisher.Observability;
using ServiceBusDemo.Messaging;
using ServiceBusDemo.Messaging.Options;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ServiceBusOptions>(builder.Configuration.GetSection(ServiceBusOptions.SectionName));
builder.Services.AddSingleton<ServiceBusClientFactory>();
builder.Services.AddScoped<ServiceBusPublisher>();
builder.Services.AddControllers();

var app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.MapControllers();

app.Run();
