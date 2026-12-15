#!/usr/bin/env bash
# Put the files from dist/ on the Day8 website for one update channel, then publish the site.
#   scripts/publish_site.sh stable        downloads/launcher/              (everyone)
#   scripts/publish_site.sh development   downloads/launcher/development/  (players who chose development updates)
# latest.json keeps the stable release at the top level (older launchers read that) and one entry per channel.
# Needs the day8-core checkout next to this repo (its services/web/deploy.sh publishes the site).
set -euo pipefail
cd "$(dirname "$0")/.."
CHANNEL="${1:?usage: publish_site.sh stable|development}"
[[ "$CHANNEL" == "stable" || "$CHANNEL" == "development" ]] || { echo "channel must be stable or development"; exit 2; }
WEB="${DAY8_WEB:-../day8-core/services/web}"
BASE="$WEB/public/downloads/launcher"
DEST="$BASE"; PREFIX=""
[[ "$CHANNEL" == "development" ]] && { DEST="$BASE/development"; PREFIX="development/"; }
mkdir -p "$DEST"
cp dist/Day8Launcher-linux-x64 dist/Day8Launcher-win-x64.exe dist/day8-launcher-linux-x64 dist/day8-launcher-win-x64.exe dist/SHA256SUMS "$DEST/"
if [[ "$CHANNEL" == "stable" ]]; then cp dist/install.sh dist/install.ps1 dist/day8-launcher.desktop dist/day8-256.png "$BASE/"; fi
# downloads/ is not in git: a fresh checkout (or a worktree) starts from the live list, never from an empty one,
# or the other channel's entry (and the top-level stable release that older launchers and the installers read) is lost.
if [[ ! -f "$BASE/latest.json" ]]; then
  curl -fsS https://day8.steelhullstudio.nl/downloads/launcher/latest.json -o "$BASE/latest.json" \
    || { echo "no local latest.json and the live one could not be fetched; not publishing"; exit 1; }
fi
python3 - "$BASE/latest.json" dist/latest.json "$CHANNEL" "$PREFIX" <<'PY'
import json, os, sys
site_path, built_path, channel, prefix = sys.argv[1:5]
site = json.load(open(site_path)) if os.path.exists(site_path) else {}
built = json.load(open(built_path))
entry = {"version": built["version"], "files": {k: {"file": prefix + v["file"], "sha256": v["sha256"]} for k, v in built["files"].items()}}
ch = site.setdefault("channels", {})
if "version" in site and "stable" not in ch: ch["stable"] = {"version": site["version"], "files": site["files"]}
ch[channel] = entry
key = lambda e: tuple(int(x) for x in e["version"].split("."))
if channel == "stable":
    site["version"], site["files"] = entry["version"], entry["files"]
    if "development" not in ch or key(ch["development"]) < key(entry): ch["development"] = entry
json.dump(site, open(site_path, "w"), indent=2)
print("latest.json:", {c: e["version"] for c, e in ch.items()})
PY
( cd "$WEB" && bash deploy.sh | tail -1 )
