# RTX Lens on Linux

> **Unofficial Linux port of RTX Lens, made with AI assistance.** The port was written with the help of an AI coding
> assistant (Claude, via Claude Code) on top of the original Windows project by [Codeh4ck](https://github.com/Codeh4ck/RTXLens).
> The original author did not create, review, or support this port. It is not the official RTX Lens release.
>
> Only some features were tested, on one NVIDIA RTX 5090 with a Thermal Grizzly WireView Pro II and a phone.
> The rest is implemented but **not verified on hardware** (see the table below).

This is a port of [RTX Lens](https://github.com/Codeh4ck/RTXLens) to Linux (the `main` branch of this repository). It
provides the same service, desktop app, and notifier as the Windows version. The mobile app works without changes.

## Installation

Requirements: NVIDIA driver (with `libnvidia-api.so.1` and `libnvidia-ml.so.1`), .NET 10, systemd, PipeWire or PulseAudio.

```bash
sudo apt install dotnet-sdk-10.0
```

```bash
bash linux/install.sh
```

Run the script as your regular user (it will ask for sudo). It installs:

| What | Where |
| --- | --- |
| Program | `/opt/rtxlens` |
| Service (runs as root) | `rtxlens.service` |
| Settings and history (readable by the installing user's group) | `/var/lib/rtxlens` |
| udev rule (ModemManager leaves WireView alone) | `/etc/udev/rules.d/70-rtxlens.rules` |
| Notifier autostart | `~/.config/autostart/rtxlens-notifier.desktop` |

Then open **RTX Lens** from your application menu. Logs: `journalctl -u rtxlens -f`.

The installer first builds the program in `~/.cache`, then replaces `/opt/rtxlens` with the new version. If the service
fails to start, it restores the previous version and its unit file, and the script exits with an error.

The installer refuses to run if `dotnet` (after resolving symbolic links) or any of its parent directories is not owned
by root or is writable by group or others. The service runs as root, so it must not execute a file that a regular user
could replace. `/usr/lib/dotnet/dotnet` from the APT package passes this check.

Update: run `bash linux/install.sh` again (your settings are kept).
Uninstall: `bash linux/uninstall.sh` (add `--purge` to also delete settings).

## Tray mode

To keep the program running when you close the window, enable **Close to system tray** in **Settings**. Restore the
window from the icon in the top bar, and quit the program with **Exit** in its menu. To start with your session, enable
**Start at sign-in**, optionally starting minimized.

## What works

| Feature | Status on Linux | Verified on hardware |
| --- | --- | --- |
| Thermal Grizzly WireView Pro II: pins, power, temperatures, faults | works | yes (firmware 5, RTX 5090) |
| WireView: reading device settings | works | yes |
| WireView: writing settings, clearing faults | same code as Windows | **no** |
| NVIDIA: clocks, voltage, core and VRAM temperature, fans, PCIe, limits | works | yes (RTX 5090) |
| GPU power limit change through warnings (NVML) | implemented | **no** |
| Shut down the computer after a warning (`systemctl poweroff`) | implemented | **no** |
| ASUS Astral: per-pin currents (via `/dev/i2c-*`) | implemented | **no**, no card |
| MSI Ai1300TS / Ai1600TS power supplies (hidraw) | implemented | **no**, no PSU |
| Mobile app: pairing and local network access | works | yes (phone) |
| Tray icon, close to tray | works | yes (GNOME) |
| Warning popups and sounds | implemented | **no** |

## Differences from Windows

- Windows use the system title bar instead of a custom Windows-style one.
- **No** MSI Afterburner Safeguard+ (Afterburner does not exist on Linux).
- **No** Corsair Xeneon Edge widget (requires iCUE).
- **No** hotspot or per-chip VRAM temperatures on RTX 50. On Windows this is done by the PawnIO driver; the VRAM
  junction temperature is available.
- **No** automatic UPnP port forwarding. Configure your router manually.
- Firewall: the app option adds a `ufw` rule limited to private networks: `10.0.0.0/8`, `172.16.0.0/12`, and
  `192.168.0.0/16`. Add access from outside your network with a separate `ufw` rule.
- The app does not check for updates itself, because upstream releases are Windows installers.
- Phone pairing can be managed by root and by the user who ran the installer.
- Pairing data is stored in a file readable only by root (on Windows it is encrypted with DPAPI).
- The local API rejects requests coming from web pages in a browser (with an `Origin` or `Sec-Fetch-Site` header).

## Troubleshooting

- **The pairing QR code button is greyed out:** in **Configuration → Mobile Access**, enable access, select your local
  IPv4 address, enter your public IPv4 address, then **Apply**. The public address is required even on the local network,
  but the router port does not need to be open.
- **No WireView:** check `ls /dev/serial/by-id/` and `journalctl -u rtxlens`. Do not run another program that uses the
  same port at the same time. If the plugin was disabled automatically, enable it in **Configuration**.
- **No tray icon (GNOME):** you need the AppIndicator extension. Without it, the window cannot hide to the tray.

## Updating from the original

```bash
git fetch upstream
git rebase upstream/main
```

The `upstream` remote points to the original repository, and pushing to it is disabled. If you don't have it yet:

```bash
git remote add upstream https://github.com/Codeh4ck/RTXLens.git
git remote set-url --push upstream DISABLED
```

Enable `git rerere` (`git config rerere.enabled true`) so repeated conflicts resolve automatically.
Run both test suites after a rebase (commands below).

## Working on the code

```bash
dotnet run --project tests/Backend -c Release
```

```bash
dotnet run --project tests/Desktop -c Release
```

Run shell scripts with `bash` if the repository is on NTFS (no executable bit).
