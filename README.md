# VirtualPadMapper

A lightweight **WPF** virtual gamepad remapper for Windows that translates physical **keyboard keys and mouse inputs** into a virtual **Xbox 360** or **DualShock 4** controller via **ViGEmBus** — built for PC gaming, Xbox Remote Play, and PlayStation Remote Play / Chiaki.

**[Documentation & Website](https://virtualpadmapper.github.io/VirtualPadMapper/)** • **[Download Latest Release](https://github.com/VirtualPadMapper/VirtualPadMapper/releases/latest)**

![VirtualPadMapper Main Window](docs/assets/screenshot-mappings.png)

## Features

- **Virtual Xbox 360 & DualShock 4 Switching**: Emulates standard XInput (Xbox 360) and DualShock 4 hardware using `Nefarius.ViGEm.Client` and updates button labels automatically (`A/B/X/Y/LB/RB/LT/RT` vs `Cross/Circle/Square/Triangle/L1/R1/L2/R2`).
- **Full Keyboard & Mouse Remapping + Input Suppression**:
  - Map any key or mouse button (`LMB`, `RMB`, `MMB`, `Mouse 4`, `Mouse 5`) to gamepad buttons, triggers, D-pad, or stick directions.
  - Enable **Suppress** per binding so games only receive the virtual controller input instead of the original keyboard/mouse press.
  - Edit physical inputs directly from the table dropdown, or click **+ Add Mapping** / **Rebind** to capture the next key or mouse press.
- **Mouse-to-Stick Aiming with Anti-Deadzone Compensation**:
  - Uses Windows Raw Input (`WM_INPUT`) relative deltas while suppressing the desktop cursor.
  - Configurable **Anti-Deadzone** boost (so small mouse movements immediately clear the game's internal stick deadzone), **Circular / Axial** deadzone shape, **X/Y Sensitivity**, **Response Curve**, **Smoothing / Decay**, and **Invert Y**.
- **Safety & Emergency Stop**:
  - Customizable toggle hotkey (defaults to **`Ctrl + Alt + End`**, with presets for `Ctrl + Alt + Backspace` and `F12`) that is never suppressed and immediately restores mouse/keyboard control.
  - **`Ctrl + Alt + Del` / Secure Desktop Failsafe**: automatically disconnects the virtual controller and releases all hooks if Windows switches away from the interactive desktop (e.g., `Ctrl+Alt+Del`, Lock Screen, or UAC).
  - **`Alt + Tab` Passthrough**: switch windows cleanly while remapping is active, even when `Tab` is mapped and suppressed.
- **Live Virtual Controller Monitor**: Real-time Left/Right stick visualizers (including anti-deadzone overlay), LT/RT trigger bars, active button readout, and event log.
- **JSON Profiles**: Save, create, import, and export profiles under `%AppData%\VirtualPadMapper\profiles\`.

## Prerequisites

1. **Windows 10 / 11 (x64)**
2. **[ViGEmBus Driver](https://github.com/nefarius/ViGEmBus/releases/latest)** *(required to create virtual Xbox 360 and DualShock 4 devices)*
3. **[.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0)** *(if running the framework-dependent release executable)*

## Quick Start

1. Download `VirtualPadMapper-win-x64.exe` from the [Releases](../../releases) page (or build from source below).
2. Install **ViGEmBus** (if not already installed, the app displays a banner with a one-click download link).
3. Launch `VirtualPadMapper.exe` — it starts with a **Default FPS** profile (`WASD` → Left Stick, `R` → `X`, `Space` → `A`, `LMB`/`RMB` → `RT`/`LT`, Mouse → Right Stick with `18%` anti-deadzone).
4. Click **START REMAPPING** (press **`Ctrl + Alt + End`** anytime to stop).

## Build From Source

Requires **.NET 10 SDK** (or Visual Studio 2026 with .NET desktop development):

```powershell
git clone https://github.com/VirtualPadMapper/VirtualPadMapper.git
cd VirtualPadMapper
dotnet test VirtualPadMapper.sln -c Release
dotnet run --project VirtualPadMapper/VirtualPadMapper.csproj -c Release
```

To publish a single-file Release `.exe`:

```powershell
dotnet publish VirtualPadMapper/VirtualPadMapper.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o publish
```

## License

This project is licensed under the [MIT License](LICENSE).
