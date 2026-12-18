#!/usr/bin/env bash
# From the project root on the owner's PC (Git Bash):  bash deploy/deploy.sh
# Builds here, uploads over SSH, rebuilds only the pharos container. Never touches other apps on the server.
set -euo pipefail
host=${PHAROS_HOST:-root@2.25.20.56}
out=$(mktemp -d); trap 'rm -rf "$out"' EXIT
export DOTNET_CLI_TELEMETRY_OPTOUT=1
# Build the web app in a separate copy: a running dev server locks files in clients/web/node_modules
mkdir "$out/web" && tar -C clients/web --exclude=./node_modules --exclude=./dist -c . | tar -C "$out/web" -x
(cd "$out/web" && npm ci --no-audit --no-fund --loglevel=error && npm run build)
dotnet publish src/Pharos.Api -c Release -o "$out/app" --nologo -v q --disable-build-servers
rm -f "$out/app/appsettings.Development.json"
mkdir -p "$out/app/wwwroot" "$out/company" && cp -r "$out/web/dist/." "$out/app/wwwroot/" && rm -rf "$out/web"
mkdir -p "$out/app/assets/brand" && cp assets/brand/pharosline-logo.png "$out/app/assets/brand/"
cp -r CLAUDE.md docs "$out/company/" && mkdir -p "$out/company/knowledge"
cp deploy/Dockerfile deploy/docker-compose.yml "$out/"
tar -C "$out" -cz . | ssh -o BatchMode=yes "$host" 'set -e; rm -rf /opt/pharos/build.new; mkdir -p /opt/pharos/build.new; tar -C /opt/pharos/build.new --no-same-owner -xz
  rm -rf /opt/pharos/build.old; [ -d /opt/pharos/build ] && mv /opt/pharos/build /opt/pharos/build.old; mv /opt/pharos/build.new /opt/pharos/build
  cd /opt/pharos/build; docker image tag pharos-app:latest pharos-app:previous 2>/dev/null || true
  docker compose build -q'
[ -n "${BUILD_ONLY:-}" ] || ssh -o BatchMode=yes "$host" 'cd /opt/pharos/build && docker compose up -d && for i in $(seq 40); do curl -fsS http://127.0.0.1:5180/api/health && exit 0; sleep 3; done; docker logs --tail 40 pharos-app; exit 1'
