# Base images are pinned by digest rather than the floating 11.0 tag. Two builds
# of the same commit must produce the same image, and a rollback to a recorded
# digest is only a rollback if the base cannot move underneath it. Refresh these
# deliberately, in a reviewed commit.
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0@sha256:6a14ece77c00a311b43289dd63ba7ae5aec70242374648fb9c32e629a1434f7d AS build
WORKDIR /app

# Copy the shared backend build settings for NuGet package management
COPY ["src/backend/global.json", "src/backend/"]
COPY ["src/backend/NuGet.Config", "src/backend/"]
COPY eng/identity/ eng/identity/
RUN cd eng/identity && sha256sum -c SHA256SUMS
COPY [".editorconfig", "./"]
COPY ["src/backend/Directory.Build.targets", "src/backend/"]
COPY ["scripts/quality/SourceSizeAnalyzer.cs", "scripts/quality/"]
COPY ["src/backend/Directory.Build.props", "src/backend/"]
COPY ["src/backend/Directory.Packages.props", "src/backend/"]

# Copy project files and restore dependencies
COPY ["src/backend/sankrav-retail/Sankrav.Retail.Api/Sankrav.Retail.Api.csproj", "src/backend/sankrav-retail/Sankrav.Retail.Api/"]
COPY ["src/backend/sankrav-retail/Sankrav.Retail.Application/Sankrav.Retail.Application.csproj", "src/backend/sankrav-retail/Sankrav.Retail.Application/"]
COPY ["src/backend/sankrav-retail/Sankrav.Retail.Domain/Sankrav.Retail.Domain.csproj", "src/backend/sankrav-retail/Sankrav.Retail.Domain/"]
COPY ["src/backend/sankrav-retail/Sankrav.Retail.Infrastructure/Sankrav.Retail.Infrastructure.csproj", "src/backend/sankrav-retail/Sankrav.Retail.Infrastructure/"]
COPY ["src/backend/shared/Sankrav.Retail.Shared.Web/Sankrav.Retail.Shared.Web.csproj", "src/backend/shared/Sankrav.Retail.Shared.Web/"]

# Restore NuGet packages
COPY ["src/backend/shared/Sankrav.Retail.Shared.Contracts/Sankrav.Retail.Shared.Contracts.csproj", "src/backend/shared/Sankrav.Retail.Shared.Contracts/"]
COPY ["src/backend/shared/Sankrav.Retail.Shared.Security/Sankrav.Retail.Shared.Security.csproj", "src/backend/shared/Sankrav.Retail.Shared.Security/"]
ARG TARGETARCH
RUN case "$TARGETARCH" in \
        amd64) echo linux-x64 ;; \
        arm64) echo linux-arm64 ;; \
        *) echo "Unsupported architecture: $TARGETARCH" >&2; exit 1 ;; \
    esac > /tmp/rid
# The SDK reads its version pin from the working directory.
WORKDIR /app/src/backend
RUN dotnet restore -r "$(cat /tmp/rid)" "sankrav-retail/Sankrav.Retail.Api/Sankrav.Retail.Api.csproj"
WORKDIR /app

# Copy the rest of the backend source code
COPY ["src/backend/sankrav-retail/", "src/backend/sankrav-retail/"]
COPY ["src/backend/shared/", "src/backend/shared/"]

# Build and publish the API project
# CI analyzes the whole solution in its own job, so image builds skip the slow analyzers.
ENV RunAnalyzers=false
WORKDIR "/app/src/backend/sankrav-retail/Sankrav.Retail.Api"
RUN DOTNET_ENVIRONMENT=Development dotnet run --no-launch-profile --no-restore -c Release -- codegen write \
    && dotnet publish "Sankrav.Retail.Api.csproj" --no-restore -c Release -r "$(cat /tmp/rid)" \
        -o /app/publish -p:UseAppHost=false -p:SatelliteResourceLanguages=en

# Use the ASP.NET 11.0 runtime for the final image
FROM mcr.microsoft.com/dotnet/aspnet:11.0@sha256:ec42ae2b180bd5ac1bb71d9aa746edacde13428a75ebc4d859917742a63edc30 AS runtime
WORKDIR /app

# Installed before the user switch, which needs root. libgssapi-krb5-2 is a
# PostgreSQL connectivity dependency; curl serves the container health check.
# Upgrade glibc packages until the pinned base digest includes CVE-2026-136270.
# The base ships a standalone Pebble supervisor. These containers launch their entrypoint directly.
RUN rm -f /usr/bin/pebble \
    && apt-get update \
    && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends libgssapi-krb5-2 curl \
    && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends --only-upgrade \
        libc-bin libc-gconv-modules-extra libc6 login.defs passwd \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS="8080;8081"

EXPOSE 8080 8081

RUN mkdir -p /var/retail-keys && chown "$APP_UID:$APP_UID" /var/retail-keys && chmod 700 /var/retail-keys

# APP_UID is the non-root account the .NET base image already ships (1654).
# Only the shared data-protection key ring needs a writable volume.
USER $APP_UID

# Run the app
ENTRYPOINT ["dotnet", "Sankrav.Retail.Api.dll"]
