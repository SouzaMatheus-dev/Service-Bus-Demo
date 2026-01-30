using ServiceBusDemo.Messaging;
using ServiceBusDemo.Messaging.Options;
using Worker.Audit;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.Configure<ServiceBusOptions>(builder.Configuration.GetSection(ServiceBusOptions.SectionName));
builder.Services.Configure<ProcessorOptions>(builder.Configuration.GetSection(ProcessorOptions.SectionName));
builder.Services.AddSingleton<ServiceBusClientFactory>();
builder.Services.AddHostedService<AuditWorker>();

var host = builder.Build();
host.Run();
