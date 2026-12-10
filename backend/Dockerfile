# syntax=docker/dockerfile:1

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first so the layer is cached until a project/package file changes.
COPY global.json Directory.Build.props Directory.Packages.props FeeLedger.sln ./
COPY src/FeeLedger.Domain/FeeLedger.Domain.csproj src/FeeLedger.Domain/
COPY src/FeeLedger.Application/FeeLedger.Application.csproj src/FeeLedger.Application/
COPY src/FeeLedger.Infrastructure/FeeLedger.Infrastructure.csproj src/FeeLedger.Infrastructure/
COPY src/FeeLedger.Api/FeeLedger.Api.csproj src/FeeLedger.Api/
RUN dotnet restore src/FeeLedger.Api/FeeLedger.Api.csproj

# .editorconfig drives the analyzers (warnings are errors) and marks EF migrations as generated
# code; without it the image build fails on rules the local/CI build never sees.
COPY .editorconfig ./
COPY src/ src/
RUN dotnet publish src/FeeLedger.Api/FeeLedger.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_gcServer=1
EXPOSE 8080
COPY --from=build /app/publish .
USER $APP_UID
# Liveness: GET /health/live, readiness (Postgres + Redis): GET /health — probed by the orchestrator.
ENTRYPOINT ["dotnet", "FeeLedger.Api.dll"]
