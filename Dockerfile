# DAOlicious — container for the Fly.io deployment.
#
# The image mirrors the repo structure under /app, because the web app, ingest CLI and
# Python pipeline resolve paths relative to the repo root (e.g. 5 levels above
# bin/<Config>/<tfm>, score_bridge.py expects bin/Debug/<tfm>). The target framework <tfm>
# is read from Directory.Build.props, so a .NET major bump needs no edit here.

# ---------------------------------------------------------------------------
# Build: .NET
# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:11.0-resolute AS build
WORKDIR /src
COPY . .
# Analyzers and code style are enforced by the required CI check before every merge;
# here they only cost time (about 5x slower compile) and do not change the output.
# The NuGet cache mount survives between builds on the builder, so restore downloads nothing.
# The scorer starts anew for every import: precompiled (ReadyToRun) it needs 27 MB instead of the
# 57 MB it takes when it compiles itself at each start (ADR 0003). Without tiered compilation it
# also stays there for a batch: recompiling its busy methods took 60 MB more after a few recipes.
# The web app is built the same way, so it keeps its size once every page was open (ADR 0003).
RUN --mount=type=cache,id=nuget,target=/root/.nuget/packages \
    tfm=$(sed -n 's:.*<TargetFramework>[[:space:]]*\([^<[:space:]]*\)[[:space:]]*</TargetFramework>.*:\1:p' Directory.Build.props | head -n 1) \
 && test -n "$tfm" \
 && dotnet publish src/DAOlicious.Web/DAOlicious.Web.csproj -c Release \
        -p:RunAnalyzers=false -p:EnforceCodeStyleInBuild=false \
        --use-current-runtime --self-contained false -p:PublishReadyToRun=true \
        -p:TieredCompilation=false \
        -o "/out/src/DAOlicious.Web/bin/Release/$tfm" \
 && dotnet publish src/DAOlicious.Ingest.Cli/DAOlicious.Ingest.Cli.csproj -c Release \
        -p:RunAnalyzers=false -p:EnforceCodeStyleInBuild=false \
        --use-current-runtime --self-contained false -p:PublishReadyToRun=true \
        -p:TieredCompilation=false \
        -o "/out/src/DAOlicious.Ingest.Cli/bin/Debug/$tfm" \
 && cp Directory.Build.props /out/

# ---------------------------------------------------------------------------
# Speech model that the devices load (docs/features/family-voices.md). Only its script is copied
# in, so the 250 MB are fetched anew only when the version changes.
# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:11.0-resolute AS speech
COPY scripts/fetch-speech.sh /
RUN bash /fetch-speech.sh /speech

# ---------------------------------------------------------------------------
# Runtime: ASP.NET + Python for the on-demand import
# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute AS runtime
# Pango and HarfBuzz set the text of the cookbook's PDF (WeasyPrint, ADR 0100). The two fonts have
# the signs its own Latin ones lack: arrows, ticks, Cyrillic and Greek, and emoji.
RUN apt-get update \
 && apt-get install -y --no-install-recommends python3 python3-venv ca-certificates \
        libpango-1.0-0 libpangoft2-1.0-0 libharfbuzz-subset0 fonts-dejavu-core fonts-noto-color-emoji \
 && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=speech /speech/ speech/
# Dependencies first, from pyproject.toml + lockfile only: this layer stays cached until
# a dependency changes. Versions from ingest/requirements.txt, so the image is reproducible.
COPY ingest/pyproject.toml ingest/requirements.txt ingest/
RUN python3 -m venv ingest/.venv \
 && python3 -c "import tomllib; print('\n'.join(tomllib.load(open('ingest/pyproject.toml', 'rb'))['project']['dependencies']))" > /tmp/deps.txt \
 && ingest/.venv/bin/pip install --no-cache-dir -c ingest/requirements.txt -r /tmp/deps.txt \
 && rm /tmp/deps.txt \
 && ingest/.venv/bin/python -c "import weasyprint"
COPY ingest/ ingest/
# Editable install: score_bridge.py finds the repo root via __file__.
RUN ingest/.venv/bin/pip install --no-cache-dir --no-deps -e ingest/

# Full SIGHI list if present (the deploy fetches it from DAOlicious-data and aborts
# without it, ADR 0016), otherwise only the demo excerpt (CI build, forks). The same for
# the nutrition food table (ADR 0031): nutrition-cache.json when the deploy copied it; the
# demo excerpt is never used by itself (score_bridge.nutrition_table_path).
COPY data/sighi-*.json data/nutrition-*.json data/
# The chains' logos when the deploy copied them (docs/features/market-logos.md), else only a README.
COPY data/market-logos/ data/market-logos/
# The parser asks these which words are foods (known_foods.py).
COPY src/DAOlicious.Knowledge/data/ src/DAOlicious.Knowledge/data/
COPY --from=build /out/ /app/
# The demo household's recipes, rated once here instead of after every start, when the first
# people already use the app and memory is short (ADR 0038).
RUN ingest/.venv/bin/python ingest/seed_demo.py --db /app/demo-household/recipes.db
COPY deploy/entrypoint.sh /entrypoint.sh
COPY deploy/restore-data.sh deploy/watchdog.sh /app/
RUN chmod +x /entrypoint.sh /app/restore-data.sh /app/watchdog.sh

# .NET sizes its youngest heap generation after the CPU cache, which is a big server's here:
# the web app and the scorer then keep about 110 MB more than they need on a 512 MB machine
# (measured, ADR 0003). 0x800000 = 8 MB; the ingest processes inherit it.
ENV DOTNET_GCgen0size=0x800000 \
    ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    Daolicious__DbPath=/data/recipes.db \
    Daolicious__SpeechPath=/app/speech \
    Daolicious__AgentDemo__ReadyMade=/app/demo-household \
    Daolicious__DataProtectionKeysPath=/data/keys

EXPOSE 8080
ENTRYPOINT ["/entrypoint.sh"]
