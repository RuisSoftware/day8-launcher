#!/usr/bin/env bash
# Installs the Day8 Launcher for the current user (no root needed):
#   ~/.local/bin/day8-launcher-app, app menu entry and icon.
# Use a downloaded build:   ./install.sh /path/to/Day8Launcher
# Or download the latest:   curl -fsSL https://day8.steelhullstudio.nl/downloads/launcher/install.sh | bash
set -euo pipefail
BASE=https://day8.steelhullstudio.nl/downloads/launcher
BIN_DIR="$HOME/.local/bin"
APP_DIR="$HOME/.local/share/applications"
ICON_DIR="$HOME/.local/share/icons/hicolor/256x256/apps"
mkdir -p "$BIN_DIR" "$APP_DIR" "$ICON_DIR"
TARGET="$BIN_DIR/day8-launcher-app"

if [[ $# -ge 1 && -f "$1" ]]; then
  cp "$1" "$TARGET"
else
  echo "Downloading the Day8 Launcher…"
  curl -fL --progress-bar -o "$TARGET.part" "$BASE/Day8Launcher-linux-x64"
  curl -fsSL -o /tmp/day8-launcher.sha256 "$BASE/SHA256SUMS"
  want=$(grep ' Day8Launcher-linux-x64$' /tmp/day8-launcher.sha256 | cut -d' ' -f1)
  have=$(sha256sum "$TARGET.part" | cut -d' ' -f1)
  if [[ "$want" != "$have" ]]; then echo "checksum mismatch, not installing"; rm -f "$TARGET.part"; exit 1; fi
  mv "$TARGET.part" "$TARGET"
  curl -fsSL -o "$ICON_DIR/day8-launcher.png" "$BASE/day8-256.png"
fi
chmod +x "$TARGET"
SRC_DIR="$( [[ -n "${BASH_SOURCE[0]:-}" && -f "${BASH_SOURCE[0]:-}" ]] && cd "$(dirname "${BASH_SOURCE[0]}")" && pwd || true)"
[[ -n "$SRC_DIR" && -f "$SRC_DIR/day8-256.png" ]] && cp "$SRC_DIR/day8-256.png" "$ICON_DIR/day8-launcher.png"
if [[ -n "$SRC_DIR" && -f "$SRC_DIR/day8-launcher.desktop" ]]; then DESK="$SRC_DIR/day8-launcher.desktop"; else DESK=/tmp/day8-launcher.desktop; curl -fsSL -o "$DESK" "$BASE/day8-launcher.desktop"; fi
sed "s#@BIN@#$TARGET#" "$DESK" > "$APP_DIR/day8-launcher.desktop"
command -v update-desktop-database >/dev/null && update-desktop-database "$APP_DIR" >/dev/null 2>&1 || true
command -v gtk-update-icon-cache >/dev/null && gtk-update-icon-cache -q "$HOME/.local/share/icons/hicolor" >/dev/null 2>&1 || true
echo "Installed: $TARGET"
echo "Start it from your app menu (Day8 Launcher) or run: day8-launcher-app"
