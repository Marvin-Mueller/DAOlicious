#!/usr/bin/env bash
# Sets up a Claude Code cloud session for DAOlicious (SessionStart hook,
# see .claude/settings.json). Idempotent: anything already present is skipped.
# Locally (outside the cloud) the script does nothing unless started with --force.
set -euo pipefail
cd "$(dirname "$0")/.."

if [ "${CLAUDE_CODE_REMOTE:-}" != "true" ] && [ "${1:-}" != "--force" ]; then
  exit 0
fi

log() { echo "[setup-cloud] $*" >&2; }

# Git identity. Cloud containers default to a tool identity; commits made with it
# (e.g. "merge master into the branch") make GitHub add Co-authored-by trailers to the
# squash commit and list the tool as a contributor. Every commit is the maintainer's (CLAUDE.md).
git config --global user.name "Marvin Müller"
git config --global user.email "113536472+Marvin-Mueller@users.noreply.github.com"
sudo_cmd=""
[ "$(id -u)" = "0" ] || sudo_cmd="sudo"

# .NET SDK (major from Directory.Build.props). The dot.net install script is blocked
# by the cloud proxy. Order: apt (Ubuntu package, if the major already
# exists), otherwise unpack the SDK from the official Microsoft container image
# (mcr.microsoft.com, reachable) into /usr/share/dotnet.
dotnet_major="$(sed -n 's#.*<TargetFramework>net\([0-9]*\)\.0</TargetFramework>.*#\1#p' Directory.Build.props | head -1)"
[ -n "$dotnet_major" ] || { log "no <TargetFramework>netNN.0 found in Directory.Build.props"; exit 1; }
install_dotnet_from_mcr() {
  # Cloud containers are x64; on arm64 (--force) change the tag to -arm64v8.
  local registry="https://mcr.microsoft.com/v2/dotnet/sdk" tag="${dotnet_major}.0-resolute-amd64" digest layers
  layers="$(curl -sSf "$registry/manifests/$tag" \
      -H 'Accept: application/vnd.docker.distribution.manifest.v2+json' \
      | python3 -c 'import json,sys; print("\n".join(l["digest"] for l in json.load(sys.stdin)["layers"]))')" \
    || { log "MCR manifest $tag not retrievable"; exit 1; }
  $sudo_cmd mkdir -p /usr/share/dotnet
  for digest in $layers; do
    # Only layers with usr/share/dotnet yield something, the others exit with status 2.
    curl -sSfL "$registry/blobs/$digest" | $sudo_cmd tar -xz -C / --wildcards 'usr/share/dotnet/*' 2>/dev/null || true
  done
  $sudo_cmd ln -sf /usr/share/dotnet/dotnet /usr/bin/dotnet
}
if ! command -v dotnet >/dev/null 2>&1 || ! dotnet --list-sdks | grep -q "^${dotnet_major}\."; then
  log "Installing .NET ${dotnet_major} SDK"
  $sudo_cmd apt-get update -qq || true
  if ! $sudo_cmd apt-get install -y -qq "dotnet-sdk-${dotnet_major}.0" >/dev/null 2>&1; then
    log "no apt package dotnet-sdk-${dotnet_major}.0, taking the SDK from the MCR image"
    install_dotnet_from_mcr
  fi
  dotnet --list-sdks | grep -q "^${dotnet_major}\." \
    || { log ".NET ${dotnet_major} SDK not found after installation"; exit 1; }
fi
log "Restoring NuGet packages"
dotnet restore DAOlicious.slnx --nologo -v quiet >/dev/null

# Python venv for the ingest (with dev tools, versions from the lockfile).
if [ ! -x ingest/.venv/bin/pytest ]; then
  log "Creating Python venv"
  python3 -m venv ingest/.venv
  ingest/.venv/bin/pip install -q --upgrade pip
  ingest/.venv/bin/pip install -q -c ingest/requirements.txt -e "ingest[dev]"
fi

# Extension
if [ ! -d extension/node_modules ]; then
  log "npm ci (Extension)"
  (cd extension && npm ci --no-audit --no-fund --silent)
fi

# Full SIGHI list from the private data repo (ADR 0016). Works in cloud sessions
# when DAOlicious-data is connected as a project repo. Otherwise demo and tests run
# with the excerpt data/sighi-demo.json; only real imports need the full list.
if [ ! -f data/sighi-cache.json ]; then
  tmp="$(mktemp -d)"
  if git clone -q --depth 1 https://github.com/Marvin-Mueller/DAOlicious-data.git "$tmp/data" 2>/dev/null \
      && [ -f "$tmp/data/sighi-cache.json" ]; then
    cp "$tmp/data/sighi-cache.json" data/sighi-cache.json
    log "Fetched SIGHI list from DAOlicious-data"
  else
    log "DAOlicious-data not reachable: only the demo excerpt of the SIGHI list"
  fi
  rm -rf "$tmp"
fi

log "done"
