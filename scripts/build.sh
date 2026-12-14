#!/usr/bin/env bash
# Build self-contained single files (no .NET needed on the player's PC) into dist/:
#   dist/Day8Launcher-linux-x64, dist/Day8Launcher-win-x64.exe        (window app)
#   dist/day8-launcher-linux-x64, dist/day8-launcher-win-x64.exe      (command line)
# plus the Linux install files and SHA256SUMS.
set -euo pipefail
cd "$(dirname "$0")/.."
REPO="$PWD"
run() { if command -v dotnet >/dev/null; then (cd "$REPO" && "$@"); else distrobox-host-exec bash -lc "cd '$REPO' && $*"; fi; }
OPTS="--self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -v q -nologo"
mkdir -p dist
for rid in linux-x64 win-x64; do
  run dotnet publish src/Day8.Launcher.App -c Release -r $rid $OPTS -o dist/obj-app-$rid
  run dotnet publish src/Day8.Launcher.Cli -c Release -r $rid $OPTS -o dist/obj-cli-$rid
done
cp dist/obj-app-linux-x64/Day8Launcher dist/Day8Launcher-linux-x64
cp dist/obj-app-win-x64/Day8Launcher.exe dist/Day8Launcher-win-x64.exe
cp dist/obj-cli-linux-x64/day8-launcher dist/day8-launcher-linux-x64
cp dist/obj-cli-win-x64/day8-launcher.exe dist/day8-launcher-win-x64.exe
cp packaging/linux/install.sh packaging/linux/day8-launcher.desktop packaging/linux/day8-256.png packaging/windows/install.ps1 dist/
( cd dist && sha256sum Day8Launcher-linux-x64 Day8Launcher-win-x64.exe day8-launcher-linux-x64 day8-launcher-win-x64.exe > SHA256SUMS )
# Release manifest for the self-updater
VER=$(grep -o '<Version>[^<]*' Directory.Build.props | cut -d'>' -f2)
python3 - "$VER" <<'PY'
import json, sys, hashlib
v = sys.argv[1]
files = {"app-linux-x64": "Day8Launcher-linux-x64", "app-win-x64": "Day8Launcher-win-x64.exe",
         "cli-linux-x64": "day8-launcher-linux-x64", "cli-win-x64": "day8-launcher-win-x64.exe"}
out = {"version": v, "files": {k: {"file": f, "sha256": hashlib.sha256(open("dist/" + f, "rb").read()).hexdigest()} for k, f in files.items()}}
json.dump(out, open("dist/latest.json", "w"), indent=2)
print("latest.json", v)
PY
ls -la dist | grep -v obj-
