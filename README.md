<div align="center">

<img src="docs/images/logo.png" width="120" alt="GoTweaks logo">

# GoTweaks

**Your handheld's settings, one button away.**<br>
A Game Bar widget for Windows gaming handhelds: power, fan, profiles, controllers, display and overlay, all usable with the gamepad.

[![Latest release](https://img.shields.io/github/v/release/corando98/GoTweaks?label=release&color=4656D0)](https://github.com/corando98/GoTweaks/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/corando98/GoTweaks/total?color=4656D0)](https://github.com/corando98/GoTweaks/releases)
[![Tests](https://github.com/corando98/GoTweaks/actions/workflows/tests.yml/badge.svg)](https://github.com/corando98/GoTweaks/actions/workflows/tests.yml)
[![License](https://img.shields.io/badge/license-MIT%20source%20%C2%B7%20GPL--3.0%20builds-4656D0)](LICENSING.md)

[**Download**](https://github.com/corando98/GoTweaks/releases/latest) · [Install](#install) · [Features](#features) · [Devices](#supported-devices) · [Help](#help)

<img src="docs/images/quick.png" width="31%" alt="Quick tab with tiles for TDP, AutoTDP, FPS limit and more"> <img src="docs/images/legion.png" width="31%" alt="Legion tab with controller battery and settings"> <img src="docs/images/display.png" width="31%" alt="Display tab with HDR, brightness and AMD features">

</div>

## Install

1. Download `GoTweaks_Installer_<version>.zip` from the [latest release](https://github.com/corando98/GoTweaks/releases/latest) and extract it.
2. Double-click `Install.cmd` and accept the administrator prompt.
3. Press <kbd>Win</kbd> + <kbd>G</kbd>, open the widget menu and choose **GoTweaks**.

The **Setup** tab shows which optional tools are missing and installs them for you.

> [!IMPORTANT]
> **Coming from version 15.2 or older?** Run the installer once. The old certificate expired, so the in-app update can't bring you to version 16. Your settings and profiles are kept.

## Features

| | |
|---|---|
| **Quick tiles** | One tap for TDP mode, AutoTDP, FPS limit, HDR, overlay and more. Add your own keyboard shortcuts and choose which tabs you see. |
| **Power** | Custom TDP with separate boost limits, Sticky TDP, CPU Boost and EPP, and different settings for charger and battery. |
| **AutoTDP** | Finds the lowest wattage that still reaches your target FPS. |
| **Game profiles** | Your settings load when a game starts and go back when it closes. You choose what is saved per game. |
| **Controllers** | Remap buttons to gamepad, keyboard or mouse, long-press actions, sticks as a mouse, deadzones and gyro tuning. |
| **Controller emulation** | Play as Xbox 360, Xbox Elite 2, DualShock 4, DualSense, Switch Pro, Joy-Con or Steam Deck, with gyro where the target has it. |
| **Fan and lighting** | Your own fan curve for every power mode, stick lighting and power light. |
| **Overlay** | FPS, frame times, temperatures, wattage, battery and fan speed through RivaTuner Statistics Server. |
| **Display** | Resolution, refresh rate, HDR, color and brightness. |
| **AMD Radeon** | Super Resolution, Fluid Motion Frames, Anti-Lag, Boost, Chill and Image Sharpening. |
| **Lossless Scaling** | Start it and set scaling and frame generation, also per game. |

[![GoTweaks video by GameTechPlanet](https://img.youtube.com/vi/6zoOBG9X_WU/mqdefault.jpg)](https://www.youtube.com/watch?v=6zoOBG9X_WU)

*Video by [GameTechPlanet](https://www.youtube.com/@GameTechPlanet). It shows an older version.*

## Supported devices

| Device | What you get |
|---|---|
| **Legion Go, Legion Go 2** | Everything above, including controller, fan and lighting settings |
| **Legion Go S** | Power modes, lighting, controller settings, and actions for the two Legion buttons. Other buttons can't be remapped yet |
| **GPD Win 4, Win 5, Win Mini** | Power control, plus extra settings on a GPD tab |
| **Other Windows handhelds** | Profiles, overlay, display, AMD and Lossless Scaling features. TDP control needs a supported AMD chip and PawnIO |

GoTweaks needs Windows 10 or 11 and Xbox Game Bar. These tools are optional:

| Tool | Needed for |
|---|---|
| [PawnIO](https://github.com/namazso/PawnIO.Setup/releases) | TDP on devices without Lenovo's own control, fan curve override, extra sensors |
| [RivaTuner Statistics Server](https://www.guru3d.com/download/rtss-rivatuner-statistics-server-download/) | Overlay and FPS limit |
| [usbip-win2](https://github.com/vadimgrn/usbip-win2/releases) | Controller emulation. Use 0.9.8.0, because 0.9.7.8 can cause blue screens |
| [HidHide](https://github.com/nefarius/HidHide/releases) | Hides the real controller from games while emulation is on |

## Help

<details>
<summary><b>It says "Not connected to helper"</b></summary>

<br>

Press **Retry** in the widget and accept the administrator prompt. If it stays, [open an issue](https://github.com/corando98/GoTweaks/issues/new) with the message you see and your newest `helper_*.log` files from:

```
%LOCALAPPDATA%\Packages\PlayandBuildCustom.10365195AA1EC_8edemd50ez3gg\LocalCache\Local
```

</details>

<details>
<summary><b>The installer or the widget is blocked</b></summary>

<br>

Windows Smart App Control can block GoTweaks. You find it under **Windows Security > App & browser control**. Check what turning it off means for you first: depending on your Windows version, you may not be able to turn it on again without resetting Windows.

</details>

<details>
<summary><b>Do I need Legion Space?</b></summary>

<br>

Keep it installed: you need it for firmware updates. To remove only its Game Bar widget, run this in an administrator terminal and then uninstall **LegionGoWidget** in the Windows settings:

```
reg delete "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\GamingConfiguration" /v OEMGameBarwidget /f
```

To allow it again:

```
reg add "HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\GamingConfiguration" /v OEMGameBarwidget /t REG_SZ /d "LegionGoGameBarWidget_ra2g5j82mn5h8" /f
```

</details>

<details>
<summary><b>How do I remove GoTweaks?</b></summary>

<br>

Run `Uninstall-GoTweaks.ps1` from the installer folder with PowerShell. It removes the app and puts the system settings back.

</details>

**Found a bug?** [Open an issue](https://github.com/corando98/GoTweaks/issues) and attach the logs from **System > Debug > Export Logs**.

## Built with

[LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) · [PawnIO](https://github.com/namazso/PawnIO) · [VIIPER](https://github.com/corando98/VIIPER) · [usbip-win2](https://github.com/vadimgrn/usbip-win2) · [HidHide](https://github.com/nefarius/HidHide) · [PresentMon](https://github.com/GameTechDev/PresentMon) · [ADLX](https://github.com/GPUOpen-LibrariesAndSDKs/ADLX) · [LeGo2 Fan Control](https://github.com/Rodpad/LeGo2-Fan-Control)

## Thank you

- **[namquang93](https://github.com/namquang93)**, who started the original project
- **Mute** from the Legion Go Discord, for endless testing and feedback
- **[GameTechPlanet](https://www.youtube.com/@GameTechPlanet)**, for showing GoTweaks to so many people
- **eugenebond88, dawnofwar911, fireflamesniper** and **rayekk**, whose forks gave fixes back
- Everyone who reports issues and helps others

GoTweaks is free and made in spare time. If you'd like to support it, you can [donate](https://www.paypal.com/paypalme/corando98), but you never have to.

## License

The GoTweaks source code is under the [MIT License](LICENSE). The released builds include `libviiper.dll` and are distributed under the [GPL-3.0](COPYING). Details are in [LICENSING.md](LICENSING.md) and [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
