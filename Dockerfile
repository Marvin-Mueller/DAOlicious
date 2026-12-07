# DAOlicious — container for the Fly.io deployment.
#
# The image mirrors the repo structure under /app, because the web app, ingest CLI and
# Python pipeline resolve paths relative to the repo root (e.g. 5 levels above
# bin/<Config>/net11.0, score_bridge.py expects bin/Debug/net11.0).

# ---------------------------------------------------------------------------
# Build: .NET
# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:11.0-resolute AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/DAOlicious.Web/DAOlicious.Web.csproj -c Release \
        -o /out/src/DAOlicious.Web/bin/Release/net11.0 \
 && dotnet publish src/DAOlicious.Ingest.Cli/DAOlicious.Ingest.Cli.csproj -c Release \
        -o /out/src/DAOlicious.Ingest.Cli/bin/Debug/net11.0

# ---------------------------------------------------------------------------
# Runtime: ASP.NET + Python for the on-demand import
# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute AS runtime
RUN apt-get update \
 && apt-get install -y --no-install-recommends python3 python3-venv ca-certificates \
 && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY ingest/ ingest/
# Editable install: score_bridge.py finds the repo root via __file__.
# Versions from ingest/requirements.txt (lockfile), so that the image is reproducible.
RUN python3 -m venv ingest/.venv \
 && ingest/.venv/bin/pip install --no-cache-dir -c ingest/requirements.txt -e ingest/

# Full SIGHI list if present (the deploy fetches it from DAOlicious-data and aborts
# without it, ADR 0016), otherwise only the demo excerpt (CI build, forks).
COPY data/sighi-*.json data/
COPY --from=build /out/ /app/
COPY deploy/entrypoint.sh /entrypoint.sh
COPY deploy/restore-data.sh /app/restore-data.sh
RUN chmod +x /entrypoint.sh /app/restore-data.sh

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    Daolicious__DbPath=/data/recipes.db \
    Daolicious__DataProtectionKeysPath=/data/keys

EXPOSE 8080
ENTRYPOINT ["/entrypoint.sh"]
