#!/usr/bin/env bash
# Day8 Launcher installer for Linux (current user, no root needed).
#   curl -fsSL https://day8.steelhullstudio.nl/downloads/launcher/install.sh | bash
#   or download install.sh and run:  bash install.sh        (bash install.sh /path/to/Day8Launcher uses a local build)
#   bash install.sh --uninstall                             removes the launcher, keeps your Day8 data
# Everything Day8 lives in one folder, ~/.local/share/day8 (the Linux "AppData"):
#   launcher/Day8Launcher   the launcher (updates itself here)
#   game/ mods/ cache/      Day8 game profile and server content (made by the launcher)
# Plus: app menu entry, a desktop shortcut and the command day8-launcher-app.
set -euo pipefail
BASE=https://day8.steelhullstudio.nl/downloads/launcher
DATA="${XDG_DATA_HOME:-$HOME/.local/share}/day8"
INSTALL_DIR="$DATA/launcher"
TARGET="$INSTALL_DIR/Day8Launcher"
BIN_LINK="$HOME/.local/bin/day8-launcher-app"
APP_DIR="${XDG_DATA_HOME:-$HOME/.local/share}/applications"
ICON_DIR="${XDG_DATA_HOME:-$HOME/.local/share}/icons/hicolor/256x256/apps"
DESKTOP_DIR="$(xdg-user-dir DESKTOP 2>/dev/null || true)"
[[ -n "$DESKTOP_DIR" && "$DESKTOP_DIR" != "$HOME" ]] || DESKTOP_DIR="$HOME/Desktop"

if [[ "${1:-}" == "--uninstall" ]]; then
  rm -f "$TARGET" "$BIN_LINK" "$APP_DIR/day8-launcher.desktop" "$DESKTOP_DIR/day8-launcher.desktop" "$ICON_DIR/day8-launcher.png"
  rmdir "$INSTALL_DIR" 2>/dev/null || true
  echo "Day8 Launcher removed. Your Day8 data is still in $DATA (delete that folder to remove it too)."
  exit 0
fi

mkdir -p "$INSTALL_DIR" "$(dirname "$BIN_LINK")" "$APP_DIR" "$ICON_DIR"
TMP="$(mktemp -d)"; trap 'rm -rf "$TMP"' EXIT
SRC_DIR="$( [[ -n "${BASH_SOURCE[0]:-}" && -f "${BASH_SOURCE[0]:-}" ]] && cd "$(dirname "${BASH_SOURCE[0]}")" && pwd || true)"

echo "Day8 Launcher installer"
if [[ $# -ge 1 && -f "$1" ]]; then
  cp "$1" "$TARGET.part"
else
  echo "Downloading the Day8 Launcher…"
  curl -fL --progress-bar -o "$TARGET.part" "$BASE/Day8Launcher-linux-x64"
  curl -fsSL -o "$TMP/SHA256SUMS" "$BASE/SHA256SUMS"
  want=$(grep ' Day8Launcher-linux-x64$' "$TMP/SHA256SUMS" | cut -d' ' -f1)
  have=$(sha256sum "$TARGET.part" | cut -d' ' -f1)
  if [[ -z "$want" || "$want" != "$have" ]]; then echo "The download is damaged (checksum mismatch), not installing. Please try again."; rm -f "$TARGET.part"; exit 1; fi
fi
chmod 755 "$TARGET.part"
mv -f "$TARGET.part" "$TARGET"   # a running launcher keeps its old copy until it restarts

# Earlier versions installed the launcher itself as ~/.local/bin/day8-launcher-app: now a link.
ln -sfn "$TARGET" "$BIN_LINK"

if [[ -n "$SRC_DIR" && -f "$SRC_DIR/day8-256.png" ]]; then cp "$SRC_DIR/day8-256.png" "$ICON_DIR/day8-launcher.png"
else curl -fsSL -o "$ICON_DIR/day8-launcher.png" "$BASE/day8-256.png" || true; fi
if [[ -n "$SRC_DIR" && -f "$SRC_DIR/day8-launcher.desktop" ]]; then DESK="$SRC_DIR/day8-launcher.desktop"
else DESK="$TMP/day8-launcher.desktop"; curl -fsSL -o "$DESK" "$BASE/day8-launcher.desktop"; fi
sed "s#@BIN@#\"$TARGET\"#" "$DESK" > "$APP_DIR/day8-launcher.desktop"

# Desktop shortcut (marked trusted so GNOME/KDE start it without asking).
if [[ -d "$DESKTOP_DIR" ]]; then
  install -m 755 "$APP_DIR/day8-launcher.desktop" "$DESKTOP_DIR/day8-launcher.desktop"
  command -v gio >/dev/null && gio set "$DESKTOP_DIR/day8-launcher.desktop" metadata::trusted true >/dev/null 2>&1 || true
fi

command -v update-desktop-database >/dev/null && update-desktop-database "$APP_DIR" >/dev/null 2>&1 || true
command -v gtk-update-icon-cache >/dev/null && gtk-update-icon-cache -q "${XDG_DATA_HOME:-$HOME/.local/share}/icons/hicolor" >/dev/null 2>&1 || true

echo "Installed: $TARGET"
[[ -d "$DESKTOP_DIR" ]] && echo "Shortcut: Day8 Launcher on your desktop and in your app menu" || echo "Shortcut: Day8 Launcher in your app menu"
if [[ -z "${DAY8_NO_START:-}" && -n "${DISPLAY:-}${WAYLAND_DISPLAY:-}" ]]; then
  echo "Starting the Day8 Launcher…"
  (setsid "$TARGET" >/dev/null 2>&1 &) || true
fi
