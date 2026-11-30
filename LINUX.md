# RTX Lens Linux guide

Reference for installing, running, and maintaining the [unofficial Linux port](.github/README.md) of RTX Lens. For an overview, first-run steps, and the list of verified hardware, start with the [README](.github/README.md#hardware-support).

- [Installation](#installation)
- [Desktop app and tray](#desktop-app-and-tray)
- [Mobile access](#mobile-access)
- [Differences from Windows](#differences-from-windows)
- [Troubleshooting](#troubleshooting)
- [Maintaining the port](#maintaining-the-port)

## Installation

### Requirements

- NVIDIA driver with `libnvidia-api.so.1` and `libnvidia-ml.so.1`
- .NET 10 SDK, installed system-wide and owned by root
- systemd
- `pw-play` (PipeWire) or `paplay` (PulseAudio), for warning sounds
- `ufw`, only if you want the app to manage a firewall rule

On Debian or Ubuntu-based distributions that package it:

```bash
sudo apt install dotnet-sdk-10.0
```

### Install, update, and uninstall

Run the scripts from the repository root as your regular user. They ask for `sudo` when needed.

| Task | Command |
| --- | --- |
| Install or update, keeping settings | `bash linux/install.sh` |
| Uninstall, keeping settings | `bash linux/uninstall.sh` |
| Uninstall and delete settings and history | `bash linux/uninstall.sh --purge` |

The installer builds in `~/.cache` first, then replaces `/opt/rtxlens`. If the new service does not start, the script restores the previous program and unit file and exits with an error.

### Installed files

| What | Where |
| --- | --- |
| Program | `/opt/rtxlens` |
| Service unit (runs as root) | `/etc/systemd/system/rtxlens.service` |
| Service settings and history (readable by the installing user's group) | `/var/lib/rtxlens` |
| udev rules (keep ModemManager away from WireView, load `i2c-dev` for ASUS cards) | `/etc/udev/rules.d/70-rtxlens.rules` |
| Application menu entry | `/usr/share/applications/rtxlens.desktop` |
| Icon | `/usr/share/icons/hicolor/scalable/apps/rtxlens.svg` |
| Notifier autostart | `~/.config/autostart/rtxlens-notifier.desktop` |

### .NET ownership check

The service runs as root, so it must not execute a file that a regular user could replace. The installer stops if the resolved `dotnet` binary or any of its parent directories is not owned by root, or is writable by group or others. `/usr/lib/dotnet/dotnet` from the APT package passes this check; an SDK installed in your home directory does not.

## Desktop app and tray

Open **RTX Lens** from your application menu. The service keeps collecting readings while the app is closed.

In **Settings**:

- **Close to system tray** keeps the app running when you close the window. Restore it from the icon in the top bar, and quit with **Exit** in the icon's menu.
- **Start at sign-in** launches the app with your session, optionally minimized.

## Mobile access

The pairing steps are in the [README](.github/README.md#pair-a-phone). On Linux, also note:

- **Firewall.** The optional `ufw` rule allows only private networks: `10.0.0.0/8`, `172.16.0.0/12`, and `192.168.0.0/16`. For access from outside your network, add your own rule.
- **Port forwarding.** Configure it on the router. Automatic UPnP forwarding is not available.
- **Who can manage pairing.** Root and the user who ran the installer.
- **Pairing data.** Stored unencrypted in a file only root can read. Windows encrypts it with DPAPI.

## Differences from Windows

| Area | On Linux |
| --- | --- |
| MSI Afterburner Safeguard+ | Not available; Afterburner does not exist on Linux |
| Corsair Xeneon Edge widget | Not available; it requires iCUE |
| Hotspot and per-chip VRAM temperatures (RTX 50) | Not available; Windows reads them through the PawnIO driver. VRAM junction temperature works |
| Update checks | Not available; upstream releases are Windows installers |
| Window frame | System title bar instead of the custom Windows one |
| Warning shutdown | Uses `systemctl poweroff` |
| ASUS per-pin currents | Read through `/dev/i2c-*` |
| MSI power supplies | Accessed through hidraw |
| Local API | Rejects requests from web pages (with an `Origin` or `Sec-Fetch-Site` header) |
| Mobile access | See [Mobile access](#mobile-access) |

## Troubleshooting

Start with the service state and log:

```bash
systemctl status rtxlens
journalctl -u rtxlens -e
```

| Symptom | What to do |
| --- | --- |
| Pairing code button is greyed out | Under **Configuration → Mobile Access**, enable access, select your local IPv4 address, enter your public IPv4 address, and select **Apply**. The public address is required even on the local network, but the router port does not need to be open. |
| WireView is not detected | Check `ls /dev/serial/by-id/`. Close other programs that use the same port. If the plugin was disabled automatically, enable it in **Configuration**. |
| No tray icon on GNOME | Install and enable the AppIndicator extension. Without it, the window cannot hide to the tray. |
| Scripts do not start on NTFS or exFAT | Run them with `bash`, as shown above; these file systems have no executable bit. |

## Maintaining the port

To keep upstream updates easy to merge, put Linux code in new files with small hooks in the original code, and avoid cosmetic edits to upstream files.

### Run the tests

```bash
dotnet run --project tests/Backend -c Release
dotnet run --project tests/Desktop -c Release
```

### Updating from the original

Add the original repository once, with pushing disabled:

```bash
git remote add upstream https://github.com/Codeh4ck/RTXLens.git
git remote set-url --push upstream DISABLED
git config rerere.enabled true
```

`rerere` reuses your earlier resolutions when the same conflict returns. To update:

```bash
git fetch upstream
git rebase upstream/main
```

Run both test suites afterwards. A rebase rewrites the port's commits, so publishing it needs `git push --force-with-lease`.
