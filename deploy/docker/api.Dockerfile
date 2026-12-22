# Zebda.Api — build context: repository root.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json nuget.config Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Zebda.Domain/Zebda.Domain.csproj src/Zebda.Domain/
COPY src/Zebda.Application/Zebda.Application.csproj src/Zebda.Application/
COPY src/Zebda.Infrastructure/Zebda.Infrastructure.csproj src/Zebda.Infrastructure/
COPY src/Zebda.Api/Zebda.Api.csproj src/Zebda.Api/
RUN dotnet restore src/Zebda.Api/Zebda.Api.csproj

COPY src/ src/
# The OpenAPI document is generated (and committed) by regular builds; skip it inside the image.
RUN dotnet publish src/Zebda.Api/Zebda.Api.csproj -c Release -o /app/publish --no-restore -p:OpenApiGenerateDocuments=false

# Debian-based runtime (ICU available for the Arabic culture).
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
# libgssapi-krb5-2: Npgsql probes GSSAPI at start-up and logs a warning without it (P3 follow-up).
RUN apt-get update \
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
COPY deploy/docker/api-entrypoint.sh ./
USER app
ENTRYPOINT ["/bin/sh", "/app/api-entrypoint.sh"]
