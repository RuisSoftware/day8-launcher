#!/usr/bin/env bash
# Build day8-launcher as self-contained single files (no .NET needed on the player's PC):
#   dist/linux-x64/day8-launcher   and   dist/win-x64/day8-launcher.exe
set -euo pipefail
cd "$(dirname "$0")/.."
REPO="$PWD"
run() { if command -v dotnet >/dev/null; then (cd "$REPO" && "$@"); else distrobox-host-exec bash -lc "cd '$REPO' && $*"; fi; }
for rid in linux-x64 win-x64; do
  run dotnet publish src/Day8.Launcher.Cli -c Release -r $rid --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o dist/$rid -v q -nologo
done
( cd dist && sha256sum linux-x64/day8-launcher win-x64/day8-launcher.exe > SHA256SUMS )
ls -la dist/linux-x64 dist/win-x64
