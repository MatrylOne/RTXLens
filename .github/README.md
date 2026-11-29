<p align="center">
  <img src="https://rtxlens.com/favicon.svg" alt="" width="72" height="72">
</p>

<h1 align="center">RTX Lens for Linux</h1>

<p align="center">
  <strong>GPU power, pin currents, and temperatures at a glance.</strong><br>
  Unofficial Linux port of <a href="https://github.com/Codeh4ck/RTXLens">RTX Lens</a> by Codeh4ck.
</p>

<p align="center">
  <a href="https://github.com/MatrylOne/RTXLens/actions/workflows/linux.yml"><img src="https://github.com/MatrylOne/RTXLens/actions/workflows/linux.yml/badge.svg?branch=main" alt="Linux CI status"></a>
  <img src="https://img.shields.io/badge/.NET-10-512bd4" alt=".NET 10">
  <a href="../LICENSE.md"><img src="https://img.shields.io/badge/license-LGPL--3.0-1ad1b9" alt="License: LGPL-3.0"></a>
</p>

<p align="center">
  <a href="#installation">Installation</a> ·
  <a href="#hardware-support">Hardware support</a> ·
  <a href="#differences-from-windows">Differences from Windows</a> ·
  <a href="#troubleshooting">Troubleshooting</a> ·
  <a href="../LINUX.md">Full Linux guide</a>
</p>

RTX Lens shows how your NVIDIA GPU, its power connector, and your PSU behave under load. This port brings the monitoring service, desktop app, and warning notifier to Linux. The official Android and iPhone apps pair with it without changes.

> [!IMPORTANT]
> This project is not made, reviewed, or supported by the upstream author. The port was written with the help of an AI coding assistant (Claude, via Claude Code). Hardware testing covers one RTX 5090 with a WireView Pro II and a phone; see [Hardware support](#hardware-support) for what is and is not verified.
>
> Looking for the Windows version? Use the [official downloads](https://rtxlens.com/download).

## Features

- **Per-pin monitoring.** Compare the current on each pin of the GPU power connector, along with voltage, power, and temperatures.
- **GPU telemetry.** Follow clocks, core voltage, core and VRAM temperatures, fans, PCIe state, and limits.
- **Session recording.** Record the metrics you pick, zoom into a spike, and export an interactive HTML chart.
- **Warnings and protection.** Set thresholds per device, with popups, sounds, an optional GPU power limit, or a system shutdown. These reactions are implemented but not yet verified on Linux.
- **Phone access.** Check live readings and warning history on a paired Android phone or iPhone.
- **Runs in the background.** A systemd service keeps collecting readings when the desktop app is closed. The app can also stay in the system tray.

## Installation

There are no prebuilt packages yet. The install script builds RTX Lens from source and installs it system-wide.

**Requirements**

- NVIDIA driver with `libnvidia-api.so.1` and `libnvidia-ml.so.1`
- .NET 10 SDK, installed system-wide and owned by root
- systemd
- PipeWire or PulseAudio, for warning sounds

On Debian or Ubuntu-based distributions that package it, install the SDK with APT:

```bash
sudo apt install dotnet-sdk-10.0
```

Then clone the repository and run the installer as your regular user. It asks for `sudo` when needed.

```bash
git clone https://github.com/MatrylOne/RTXLens.git
cd RTXLens
bash linux/install.sh
```

| Task | Command |
| --- | --- |
| Update, keeping settings | `git pull && bash linux/install.sh` |
| Uninstall, keeping settings | `bash linux/uninstall.sh` |
| Uninstall and delete settings and history | `bash linux/uninstall.sh --purge` |
| Follow service logs | `journalctl -u rtxlens -f` |

If a new version fails to start, the installer restores the previous one. The [Linux guide](../LINUX.md#installation) lists every installed path and the installer's security checks.

## First run

1. Open **RTX Lens** from your application menu. Under **Configuration**, check that the plugin for your hardware is enabled, then select **Apply** after making changes.
2. Open the device's dashboard tab once it starts reporting. To record a session, open **Performance Chart** and choose **New recording**. Keep the desktop app running while you record.
3. To keep the app in the tray, enable **Close to system tray** in **Settings**. Enable **Start at sign-in** to launch it with your session.

### Pair a phone

1. Install the official companion app: [iPhone (App Store)](https://apps.apple.com/app/rtx-lens/id6836926644) or Android (the APK in the [upstream release](https://github.com/Codeh4ck/RTXLens/releases/latest)).
2. Connect the phone to the same network as the PC.
3. On the PC, open **Configuration → Mobile Access** and enable access. Select your local IPv4 address, enter your public IPv4 address, and select **Apply**. The public address is required even for local use, but you do not need to open a router port.
4. Select **Create pairing code**. On the phone, open **Settings → Scan pairing code**, scan the QR code, and approve the device on the PC.

## Hardware support

**Verified** means tested on real hardware under Linux. **Not verified** means the code is in place but has not been tested on that device.

| Hardware or feature | Linux status |
| --- | --- |
| Thermal Grizzly WireView Pro II: pins, power, temperatures, faults, reading settings | Verified (firmware 5, RTX 5090) |
| Thermal Grizzly WireView Pro II: writing settings, clearing faults | Not verified |
| NVIDIA GeForce RTX: clocks, voltage, core and VRAM temperatures, fans, PCIe, limits | Verified (RTX 5090) |
| ASUS ROG Astral and other supported ASUS-built cards: per-pin currents | Not verified |
| MSI MPG Ai1300TS / Ai1600TS PCIE5 power supplies | Not verified |
| Mobile app: pairing and local network access | Verified |
| Tray icon and close to tray | Verified (GNOME) |
| Warning popups and sounds | Not verified |
| Warning reactions: GPU power limit, system shutdown | Not verified |

<details>
<summary>Full list of supported per-pin devices</summary>

The device list comes from upstream.

**ASUS graphics cards**

- ASUS ROG Astral GeForce RTX 5080
- ASUS ROG Astral GeForce RTX 5080 OC Edition
- ASUS ROG Astral GeForce RTX 5080 White OC Edition
- ASUS ROG Astral GeForce RTX 5080 Hatsune Miku OC Edition
- ASUS ROG Astral GeForce RTX 5090 OC Edition
- ASUS ROG Astral GeForce RTX 5090 White OC Edition
- ASUS ROG Astral LC GeForce RTX 5090
- ASUS ROG Astral LC GeForce RTX 5090 OC Edition
- ASUS ROG Astral GeForce RTX 5090 BTF OC Edition (both supported board revisions)
- ASUS ROG Astral GeForce RTX 5090D OC Edition
- ASUS ROG Matrix Platinum GeForce RTX 5090 (ASUS Graphics Cards 30th Anniversary Edition)

On BTF and Matrix cards, per-pin readings cover the external 16-pin input.

**Cooler Master graphics cards**

- Cooler Master GeForce RTX 5090 OEM (ASUS-built)

**Thermal Grizzly monitors**

- WireView Pro II, Normal (N) and Reversed (R)
- WireView Pro II Noctua Edition, Normal (N) and Reversed (R)

**MSI power supplies**

- MSI MPG Ai1300TS PCIE5
- MSI MPG Ai1600TS PCIE5

</details>

## Differences from Windows

| Windows feature | On Linux |
| --- | --- |
| MSI Afterburner Safeguard+ | Not available; Afterburner does not exist on Linux |
| Corsair Xeneon Edge widget | Not available; it requires iCUE |
| Hotspot and per-chip VRAM temperatures (RTX 50) | Not available; VRAM junction temperature is |
| Automatic UPnP port forwarding | Not available; configure the router manually |
| Windows Firewall rule | Optional `ufw` rule limited to private networks |
| Automatic update checks | Not available; update from this repository |

The [Linux guide](../LINUX.md#differences-from-windows) covers the remaining differences, including access control and the local API.

## Troubleshooting

| Symptom | First check |
| --- | --- |
| Desktop app cannot connect | Run `systemctl status rtxlens` and check the logs with `journalctl -u rtxlens -e`. |
| WireView is not detected | Check that it appears in `/dev/serial/by-id/` and that no other program is using its port. If its plugin was disabled automatically, enable it in **Configuration**. |
| A reading is missing | Check the device's plugin under **Configuration**, then the tables above. |
| Pairing code button is greyed out | Fill in both IPv4 addresses under **Mobile Access** and apply them. |
| No tray icon on GNOME | Install and enable the AppIndicator extension. |

Please do not report problems with this port to the upstream project.

## Development

Run both test suites with the .NET 10 SDK:

```bash
dotnet run --project tests/Backend -c Release
dotnet run --project tests/Desktop -c Release
```

The port stays close to upstream: Linux code lives in separate files with small hooks into the original code, and a weekly CI job checks that it still rebases cleanly. See [Updating from the original](../LINUX.md#updating-from-the-original) for the process. The [upstream README](../README.md) is kept in the repository root.

## Credits and license

RTX Lens is created by [Codeh4ck](https://github.com/Codeh4ck). To support the original project, [sponsor it on GitHub](https://github.com/sponsors/Codeh4ck) or [buy the author a coffee](https://buymeacoffee.com/codehack).

Licensed under [LGPL-3.0](../LICENSE.md), the same as upstream.
