#!/usr/bin/env bash
# Builds RTX Lens as the current user, then installs it system-wide with sudo.
#   bash linux/install.sh
set -euo pipefail

if [[ $EUID -eq 0 ]]; then
    echo "Run this script as your normal user, not with sudo. It asks for sudo when it needs it." >&2
    exit 1
fi

repo="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
dotnet="$(readlink -f "$(command -v dotnet || true)")"
if [[ -z "$dotnet" ]]; then
    echo "The .NET 10 SDK is required: sudo apt install dotnet-sdk-10.0" >&2
    exit 1
fi

# Build output goes under HOME so that a source tree on NTFS or exFAT still yields executable files.
stage="${XDG_CACHE_HOME:-$HOME/.cache}/rtxlens-install"
rm -rf "$stage"

for project in Service:src/Service Desktop:src/Desktop/App Notifier:src/Desktop/Notifier; do
    echo "== Building ${project%%:*}"
    dotnet publish "$repo/${project#*:}" -c Release --self-contained false \
        -p:EnableTelemetryDebug=false -o "$stage/${project%%:*}" -v quiet --nologo
done

echo "== Installing (sudo)"
sed -e "s|@DOTNET@|$dotnet|" -e "s|@UID@|$(id -u)|" "$repo/linux/rtxlens.service" > "$stage/rtxlens.service"

sudo bash -euo pipefail -s -- "$stage" "$repo" <<'ROOT'
stage="$1"; repo="$2"
systemctl stop rtxlens.service 2>/dev/null || true
rm -rf /opt/rtxlens
install -d /opt/rtxlens
cp -r "$stage/Service" "$stage/Desktop" "$stage/Notifier" /opt/rtxlens/
chown -R root:root /opt/rtxlens
chmod -R u=rwX,go=rX /opt/rtxlens
chmod 755 /opt/rtxlens/Desktop/RTXLens.App /opt/rtxlens/Notifier/RTXLens.Notifier

install -m 644 "$stage/rtxlens.service" /etc/systemd/system/rtxlens.service
install -m 644 "$repo/linux/70-rtxlens.rules" /etc/udev/rules.d/70-rtxlens.rules
install -m 644 "$repo/linux/rtxlens.desktop" /usr/share/applications/rtxlens.desktop
install -D -m 644 "$repo/src/Desktop/App/Assets/Icons/icon.svg" /usr/share/icons/hicolor/scalable/apps/rtxlens.svg

udevadm control --reload
udevadm trigger --subsystem-match=tty
systemctl daemon-reload
systemctl enable --now rtxlens.service
ROOT

install -D -m 644 "$repo/linux/rtxlens-notifier.desktop" "${XDG_CONFIG_HOME:-$HOME/.config}/autostart/rtxlens-notifier.desktop"
pkill -x RTXLens.Notifie 2>/dev/null || true
# A running dashboard would keep the old version alive in the tray; restart it there.
if pkill -x RTXLens.App 2>/dev/null; then
    sleep 1
    (setsid /opt/rtxlens/Desktop/RTXLens.App --minimized >/dev/null 2>&1 &)
fi
(setsid /opt/rtxlens/Notifier/RTXLens.Notifier >/dev/null 2>&1 &)
rm -rf "$stage"

echo
echo "Done. Open RTX Lens from the application menu."
echo "Service logs: journalctl -u rtxlens -f"
