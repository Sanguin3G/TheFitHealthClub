# Build context: repository root (needs seed/). Railway: set Dockerfile path to api/Dockerfile.
# Exact versions, so a rebuild can never reuse an older cached image. Dependabot proposes the next patch monthly.
FROM mcr.microsoft.com/dotnet/sdk:10.0.405 AS build
WORKDIR /src
COPY api/TheFit.Api/TheFit.Api.csproj api/TheFit.Api/
RUN dotnet restore api/TheFit.Api/TheFit.Api.csproj
COPY api/TheFit.Api/ api/TheFit.Api/
RUN dotnet publish api/TheFit.Api/TheFit.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16
# Npgsql probes for GSSAPI on connect; without this lib it logs a noisy (harmless) error.
RUN apt-get update && apt-get install -y --no-install-recommends libgssapi-krb5-2 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
COPY seed/ seed/
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "TheFit.Api.dll"]
