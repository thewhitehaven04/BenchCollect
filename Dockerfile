# Node >=22.18 per web/package.json engines

FROM node:22-alpine AS spa

WORKDIR /spa
COPY web/package.json web/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY web/ ./

# VITE_API_BASE_URL deliberately unset -> generated client uses same-origin relative URLs

RUN npm run build

# SDK tag PINNED to 10.0.301 - do not substitute a floating sdk:10.0:
# global.json rollForward:latestPatch only rolls within the 10.0.3xx band.

FROM mcr.microsoft.com/dotnet/sdk:10.0.301 AS publish

WORKDIR /src
COPY global.json ./
COPY src/ ./src/

# OpenAPI doc generation disabled: MapOpenApi serves /openapi/v1.json dynamically
# at runtime, the build-time file is not needed, and this also skips the
# getdocument tool invocation. Even if left enabled it only writes
# /src/openapi.json inside this throwaway stage; the committed repo-root
# openapi.json is never touched (Docker never writes to the host).

RUN dotnet publish src/BenchCollect.Api/BenchCollect.Api.csproj -c Release \
      -o /out -p:OpenApiGenerateDocuments=false

# Alpine runtime: 136 MB uncompressed / 58.3 MB compressed (Debian base was
# 262 MB / 97.7 MB); multi-arch incl. arm64.

FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS final

# Content root = /app; WebApplication defaults to the current directory.

WORKDIR /app
COPY --from=publish /out/ ./

# wwwroot populated AFTER publish - no csproj involvement.

COPY --from=spa /spa/dist/ ./wwwroot/

# No package-install layer: alpine ships busybox wget; curl/apt are not needed.
# Base sets the invariant-globalization env; it stays set (culture audit:
# solution uses InvariantCulture and Ordinal* everywhere - no behaviour change).

ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=true

# Future one-line switch if culture data is ever needed:
# FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine-extra (+16 MB compressed).

EXPOSE 8080

# Alpine base defaults to root; built-in 'app' user (uid 1654) exists.
# USER comes after the COPY lines: copies run as root, files land root-owned
# and world-readable. Debug shell: docker exec <c> sh (plus apk if needed).

USER app

# Busybox wget (not GNU wget, not curl): /api/health is DB-free and static.

HEALTHCHECK --interval=30s --timeout=5s --start-period=10s --retries=3 \
  CMD wget -q -O /dev/null http://127.0.0.1:8080/api/health || exit 1

ENTRYPOINT ["dotnet", "BenchCollect.Api.dll"]
