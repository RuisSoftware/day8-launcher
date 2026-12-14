#!/usr/bin/env bash
# SHA256SUMS and latest.json (the self-updater's manifest) for the files in dist/.
# Run again after signing: a signature changes the exe's checksum.
set -euo pipefail
cd "$(dirname "$0")/.."
( cd dist && sha256sum Day8Launcher-linux-x64 Day8Launcher-win-x64.exe day8-launcher-linux-x64 day8-launcher-win-x64.exe > SHA256SUMS )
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
