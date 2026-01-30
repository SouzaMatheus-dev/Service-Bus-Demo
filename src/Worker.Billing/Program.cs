using ServiceBusDemo.Messaging;
using ServiceBusDemo.Messaging.Options;
using Worker.Billing;
using Worker.Billing.Infrastructure;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.Configure<ServiceBusOptions>(builder.Configuration.GetSection(ServiceBusOptions.SectionName));
builder.Services.Configure<ProcessorOptions>(builder.Configuration.GetSection(ProcessorOptions.SectionName));
builder.Services.AddSingleton<ServiceBusClientFactory>();
builder.Services.AddSingleton<IIdempotencyStore, InMemoryIdempotencyStore>();
builder.Services.AddHostedService<BillingWorker>();

var host = builder.Build();
host.Run();
