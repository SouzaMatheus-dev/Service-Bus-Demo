# Build
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["ServiceBusDemo.sln", "."]
COPY ["src/ServiceBusDemo.Contracts/ServiceBusDemo.Contracts.csproj", "src/ServiceBusDemo.Contracts/"]
COPY ["src/ServiceBusDemo.Messaging/ServiceBusDemo.Messaging.csproj", "src/ServiceBusDemo.Messaging/"]
COPY ["src/Api.Publisher/Api.Publisher.csproj", "src/Api.Publisher/"]
COPY ["src/Worker.Billing/Worker.Billing.csproj", "src/Worker.Billing/"]
COPY ["src/Worker.Audit/Worker.Audit.csproj", "src/Worker.Audit/"]
RUN dotnet restore "ServiceBusDemo.sln"
COPY src/ src/
RUN dotnet publish "src/Api.Publisher/Api.Publisher.csproj" -c Release -o /app/api --no-restore
RUN dotnet publish "src/Worker.Billing/Worker.Billing.csproj" -c Release -o /app/billing --no-restore
RUN dotnet publish "src/Worker.Audit/Worker.Audit.csproj" -c Release -o /app/audit --no-restore

# Runtime (API)
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS api
WORKDIR /app
COPY --from=build /app/api .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Api.Publisher.dll"]

# Runtime (Worker.Billing)
FROM mcr.microsoft.com/dotnet/runtime:8.0 AS billing
WORKDIR /app
COPY --from=build /app/billing .
ENTRYPOINT ["dotnet", "Worker.Billing.dll"]

# Runtime (Worker.Audit)
FROM mcr.microsoft.com/dotnet/runtime:8.0 AS audit
WORKDIR /app
COPY --from=build /app/audit .
ENTRYPOINT ["dotnet", "Worker.Audit.dll"]
