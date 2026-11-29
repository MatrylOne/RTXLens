#!/usr/bin/env bash
# Removes RTX Lens. Settings and history are kept unless --purge is given.
set -euo pipefail

if [[ $EUID -eq 0 ]]; then
    echo "Run this script as your normal user, not with sudo." >&2
    exit 1
fi

config="${XDG_CONFIG_HOME:-$HOME/.config}"
pkill -x RTXLens.Notifie 2>/dev/null || true
pkill -x RTXLens.App 2>/dev/null || true
rm -f "$config/autostart/rtxlens-notifier.desktop" "$config/autostart/rtxlens.desktop"

sudo bash -euo pipefail <<'ROOT'
systemctl disable --now rtxlens.service 2>/dev/null || true
rm -rf /opt/rtxlens /opt/rtxlens.new /opt/rtxlens.old
rm -f /etc/systemd/system/rtxlens.service /etc/udev/rules.d/70-rtxlens.rules \
      /usr/share/applications/rtxlens.desktop /usr/share/icons/hicolor/scalable/apps/rtxlens.svg
{ gtk-update-icon-cache -q -f -t /usr/share/icons/hicolor 2>/dev/null || true; }
udevadm control --reload
systemctl daemon-reload
ROOT

if [[ "${1:-}" == "--purge" ]]; then
    sudo rm -rf /var/lib/rtxlens
    rm -rf "${XDG_DATA_HOME:-$HOME/.local/share}/RTXLens"
fi

echo "RTX Lens removed."
