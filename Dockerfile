FROM node:22-alpine AS frontend-build
WORKDIR /app/frontend

ENV NPM_CONFIG_UPDATE_NOTIFIER=false
ENV NPM_CONFIG_AUDIT=false
ENV NPM_CONFIG_FUND=false

COPY src/ScrumPulse.UI/package*.json ./
RUN npm ci --silent 2>&1
COPY src/ScrumPulse.UI/ ./
RUN npm run build 2>&1

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS backend-build
WORKDIR /src

# Restored first, so the layer is reused until a project file changes
COPY Directory.Build.props ./
COPY src/ScrumPulse.Domain/ScrumPulse.Domain.csproj src/ScrumPulse.Domain/
COPY src/ScrumPulse.Application/ScrumPulse.Application.csproj src/ScrumPulse.Application/
COPY src/ScrumPulse.Infrastructure/ScrumPulse.Infrastructure.csproj src/ScrumPulse.Infrastructure/
COPY src/ScrumPulse.AI/ScrumPulse.AI.csproj src/ScrumPulse.AI/
COPY src/ScrumPulse.Migrations.PostgreSql/ScrumPulse.Migrations.PostgreSql.csproj src/ScrumPulse.Migrations.PostgreSql/
COPY src/ScrumPulse.Migrations.Sqlite/ScrumPulse.Migrations.Sqlite.csproj src/ScrumPulse.Migrations.Sqlite/
COPY src/ScrumPulse.Api/ScrumPulse.Api.csproj src/ScrumPulse.Api/

RUN dotnet restore src/ScrumPulse.Api/ScrumPulse.Api.csproj

COPY src/ src/
# Its explanations of the figures are part of the assistant
COPY wiki/Features.md wiki/
RUN dotnet publish src/ScrumPulse.Api/ScrumPulse.Api.csproj -c Release -o /app/publish

COPY --from=frontend-build /app/frontend/dist/scrum-pulse.ui/browser /app/publish/wwwroot/

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

# Npgsql needs the Kerberos library
RUN apt-get update \
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 curl \
    && rm -rf /var/lib/apt/lists/*

COPY --from=backend-build /app/publish .

# The only folder the app may write to, for SQLite
RUN mkdir data && chown $APP_UID data
ENV ConnectionStrings__DefaultConnection="Data Source=/app/data/ScrumPulse.db"

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_URLS=http://+:8080
ENV DOTNET_USE_POLLING_FILE_WATCHER=true
ENV DOTNET_HOSTBUILDER__RELOADCONFIGONCHANGE=false

EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "ScrumPulse.Api.dll"]
