# Licensing API image. Same digest-pinned SDK/runtime as the merchant API image;
# refresh them together, in a reviewed commit.
FROM mcr.microsoft.com/dotnet/sdk:11.0@sha256:6a14ece77c00a311b43289dd63ba7ae5aec70242374648fb9c32e629a1434f7d AS build
WORKDIR /app

COPY ["src/backend/global.json", "src/backend/"]
COPY [".editorconfig", "./"]
COPY ["src/backend/Directory.Build.targets", "src/backend/"]
COPY ["scripts/quality/SourceSizeAnalyzer.cs", "scripts/quality/"]
COPY ["src/backend/Directory.Build.props", "src/backend/"]
COPY ["src/backend/Directory.Packages.props", "src/backend/"]

# Every project in the API's reference closure, licensing and shared, before
# restore, so a shared project edit invalidates this layer for both images.
COPY ["src/backend/licensing/Sankrav.Retail.Admin.Api/Sankrav.Retail.Admin.Api.csproj", "src/backend/licensing/Sankrav.Retail.Admin.Api/"]
COPY ["src/backend/licensing/Sankrav.Retail.Admin.Application/Sankrav.Retail.Admin.Application.csproj", "src/backend/licensing/Sankrav.Retail.Admin.Application/"]
COPY ["src/backend/licensing/Sankrav.Retail.Admin.Domain/Sankrav.Retail.Admin.Domain.csproj", "src/backend/licensing/Sankrav.Retail.Admin.Domain/"]
COPY ["src/backend/licensing/Sankrav.Retail.Admin.Infrastructure/Sankrav.Retail.Admin.Infrastructure.csproj", "src/backend/licensing/Sankrav.Retail.Admin.Infrastructure/"]
COPY ["src/backend/shared/Sankrav.Retail.Shared.Web/Sankrav.Retail.Shared.Web.csproj", "src/backend/shared/Sankrav.Retail.Shared.Web/"]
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
RUN dotnet restore -r "$(cat /tmp/rid)" "licensing/Sankrav.Retail.Admin.Api/Sankrav.Retail.Admin.Api.csproj"
WORKDIR /app

COPY ["src/backend/licensing/", "src/backend/licensing/"]
COPY ["src/backend/shared/", "src/backend/shared/"]

# CI analyzes the whole solution in its own job, so image builds skip the slow analyzers.
ENV RunAnalyzers=false

# Production loads only pre-generated Wolverine handlers, so generate them before publishing, as the merchant
# image does. The output is compiled into the published assembly and never committed.
WORKDIR "/app/src/backend/licensing/Sankrav.Retail.Admin.Api"
RUN dotnet run --no-launch-profile --no-restore -c Release -- codegen write \
    && dotnet publish "Sankrav.Retail.Admin.Api.csproj" --no-restore -c Release -r "$(cat /tmp/rid)" \
        -o /app/publish -p:UseAppHost=false -p:SatelliteResourceLanguages=en

FROM mcr.microsoft.com/dotnet/aspnet:11.0@sha256:ec42ae2b180bd5ac1bb71d9aa746edacde13428a75ebc4d859917742a63edc30 AS runtime
WORKDIR /app

# libgssapi-krb5-2 is a PostgreSQL connectivity dependency; curl serves the
# container health check. Upgrade glibc packages until the pinned base digest
# includes CVE-2026-136270.
# The base ships a standalone Pebble supervisor. These containers launch their entrypoint directly.
RUN rm -f /usr/bin/pebble \
    && apt-get update \
    && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends libgssapi-krb5-2 curl \
    && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends --only-upgrade \
        libc-bin libc-gconv-modules-extra libc6 login.defs passwd \
    && rm -rf /var/lib/apt/lists/*

COPY --from=build /app/publish .

# Production unless the deployment says otherwise; the local stack states
# Development explicitly. The API never migrates: schema belongs to the
# licensing migration image (Dockerfile.migrate).
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080

EXPOSE 8080

RUN install -d -m 0700 -o "$APP_UID" /var/lib/intelibill/licensing-keys

USER $APP_UID

ENTRYPOINT ["dotnet", "Sankrav.Retail.Admin.Api.dll"]
