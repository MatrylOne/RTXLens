#!/usr/bin/env bash
# Builds RTX Lens as the current user, then installs it system-wide with sudo.
#   bash linux/install.sh
set -euo pipefail

if [[ $EUID -eq 0 ]]; then
    echo "Run this script as your normal user, not with sudo. It asks for sudo when it needs it." >&2
    exit 1
fi

# Succeeds when $1 and every directory above it are owned by uid $2 and not writable by group or others.
# The root service executes the .NET host, so a user-writable link in that chain would be a privilege escalation.
path_owned_safely() {
    local path owner="$2" uid mode
    path="$(readlink -f -- "$1")" || return 1
    while :; do
        read -r uid mode < <(stat -c '%u %a' -- "$path") || return 1
        if [[ "$uid" != "$owner" ]] || (( 8#$mode & 022 )); then
            echo "Refusing $path: it and its parent directories must be owned by uid $owner and not writable by group or others." >&2
            return 1
        fi
        [[ "$path" == / ]] && return 0
        path="$(dirname -- "$path")"
    done
}

repo="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"

dotnet_cmd="$(command -v dotnet || true)"
dotnet=""
if [[ -n "$dotnet_cmd" ]]; then
    dotnet="$(readlink -f -- "$dotnet_cmd" || true)"
fi
if [[ -z "$dotnet" || ! -f "$dotnet" || ! -x "$dotnet" ]]; then
    echo "The .NET 10 SDK is required: sudo apt install dotnet-sdk-10.0" >&2
    exit 1
fi
if [[ ! "$dotnet" =~ ^[A-Za-z0-9/._+-]+$ ]]; then
    echo "The dotnet path contains characters that cannot go into the unit file: $dotnet" >&2
    exit 1
fi
path_owned_safely "$dotnet" 0 || exit 1

uid="$(id -u)"
gid="$(id -g)"

# Build output goes under HOME so that a source tree on NTFS or exFAT still yields executable files.
cache="${XDG_CACHE_HOME:-$HOME/.cache}"
mkdir -p -- "$cache"
stage="$(mktemp -d "$cache/rtxlens-install.XXXXXX")"
chmod 700 -- "$stage"
trap 'rm -rf -- "$stage"' EXIT

for project in Service:src/Service Desktop:src/Desktop/App Notifier:src/Desktop/Notifier; do
    echo "== Building ${project%%:*}"
    dotnet publish "$repo/${project#*:}" -c Release --self-contained false \
        -p:EnableTelemetryDebug=false -o "$stage/${project%%:*}" -v quiet --nologo
done

# Plain substitution in bash: the values are never interpreted as sed or pattern syntax.
unit="$(<"$repo/linux/rtxlens.service")"
unit="${unit//@DOTNET@/"$dotnet"}"
unit="${unit//@UID@/"$uid"}"
unit="${unit//@GID@/"$gid"}"
if [[ "$unit" =~ @[A-Z]+@ ]]; then
    echo "Unit file still has a placeholder after substitution." >&2
    exit 1
fi
printf '%s\n' "$unit" > "$stage/rtxlens.service"

if [[ -n "$(find "$stage" -type l -print -quit)" ]]; then
    echo "The build produced symbolic links; refusing to install them." >&2
    exit 1
fi

echo "== Installing (sudo)"
sudo bash -euo pipefail -s -- "$stage" "$repo" <<'ROOT'
stage="$1"; repo="$2"
app=/opt/rtxlens; new=/opt/rtxlens.new; old=/opt/rtxlens.old
unit=/etc/systemd/system/rtxlens.service
backup="$(mktemp -d)"
trap 'rm -rf -- "$backup" "$new"' EXIT
had_app=0; had_unit=0

# Build the new tree next to the live one, so that a failure here leaves the running version untouched.
rm -rf -- "$new" "$old"
install -d -m 755 -- "$new"
cp -r -- "$stage/Service" "$stage/Desktop" "$stage/Notifier" "$new/"
if [[ -n "$(find "$new" -type l -print -quit)" ]]; then
    echo "Refusing to install symbolic links from the build." >&2
    exit 1
fi
chown -R root:root -- "$new"
chmod -R u=rwX,go=rX -- "$new"
chmod 755 -- "$new/Desktop/RTXLens.App" "$new/Notifier/RTXLens.Notifier"

if [[ -f "$unit" && ! -L "$unit" ]]; then
    cp -p -- "$unit" "$backup/rtxlens.service"
    had_unit=1
fi

systemctl stop rtxlens.service 2>/dev/null || true
if [[ -e "$app" || -L "$app" ]]; then
    mv -T -- "$app" "$old"
    had_app=1
fi
mv -T -- "$new" "$app"

# Everything from here on either leaves the new version running or puts the previous one back.
deploy() {
    rm -f -- "$unit" &&
    install -m 644 -- "$stage/rtxlens.service" "$unit" &&
    rm -f -- /etc/udev/rules.d/70-rtxlens.rules &&
    install -m 644 -- "$repo/linux/70-rtxlens.rules" /etc/udev/rules.d/70-rtxlens.rules &&
    rm -f -- /usr/share/applications/rtxlens.desktop &&
    install -m 644 -- "$repo/linux/rtxlens.desktop" /usr/share/applications/rtxlens.desktop &&
    rm -f -- /usr/share/icons/hicolor/scalable/apps/rtxlens.svg &&
    install -D -m 644 -- "$repo/src/Desktop/App/Assets/Icons/icon.svg" /usr/share/icons/hicolor/scalable/apps/rtxlens.svg &&
    # GNOME reads icon-theme.cache and ignores icons missing from it, so refresh it. Not every system has this tool.
    { gtk-update-icon-cache -q -f -t /usr/share/icons/hicolor 2>/dev/null || true; } &&
    udevadm control --reload &&
    udevadm trigger --subsystem-match=tty &&
    systemctl daemon-reload &&
    systemctl enable rtxlens.service &&
    systemctl start rtxlens.service &&
    sleep 3 &&
    systemctl is-active --quiet rtxlens.service
}

if ! deploy; then
    set +e
    echo "The new version did not start. Restoring the previous one." >&2
    systemctl stop rtxlens.service 2>/dev/null
    rm -rf -- "$app"
    if (( had_app )); then mv -T -- "$old" "$app"; fi
    rm -f -- "$unit"
    if (( had_unit )); then
        install -m 644 -- "$backup/rtxlens.service" "$unit"
    else
        systemctl disable rtxlens.service 2>/dev/null
    fi
    systemctl daemon-reload
    if (( had_app || had_unit )); then
        if systemctl start rtxlens.service && sleep 3 && systemctl is-active --quiet rtxlens.service; then
            echo "The previous version is running again." >&2
        else
            echo "The previous version did not start either." >&2
        fi
    fi
    echo "Installation failed. Logs: journalctl -u rtxlens -e" >&2
    exit 1
fi

# The new version runs; only now drop the previous one.
rm -rf -- "$old"
ROOT

install -D -m 644 "$repo/linux/rtxlens-notifier.desktop" "${XDG_CONFIG_HOME:-$HOME/.config}/autostart/rtxlens-notifier.desktop"
pkill -x RTXLens.Notifie 2>/dev/null || true
# A running dashboard would keep the old version alive in the tray; restart it there.
if pkill -x RTXLens.App 2>/dev/null; then
    sleep 1
    (setsid /opt/rtxlens/Desktop/RTXLens.App --minimized >/dev/null 2>&1 &)
fi
(setsid /opt/rtxlens/Notifier/RTXLens.Notifier >/dev/null 2>&1 &)

echo
echo "Done. Open RTX Lens from the application menu."
echo "Service logs: journalctl -u rtxlens -f"
