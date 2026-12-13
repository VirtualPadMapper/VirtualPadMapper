# VirtualPadMapper

A lightweight **WPF** virtual gamepad remapper for Windows that translates physical **keyboard keys and mouse inputs** into a virtual **Xbox** or **DualShock** controller via **ViGEmBus** — built for PC gaming, Xbox Series X|S Remote Play, and PlayStation 5 Remote Play / Chiaki.

**[Documentation & Website](https://virtualpadmapper.github.io/)** • **[Download Latest Release](https://github.com/VirtualPadMapper/VirtualPadMapper/releases/latest)**

![VirtualPadMapper Main Window](docs/assets/screenshot-mappings.png)

![VirtualPadMapper Controller Map](docs/assets/screenshot-controller-map.png)

## Features

- **Virtual Xbox & DualShock Switching**: Emulates standard Xbox (XInput) and DualShock hardware using `Nefarius.ViGEm.Client` and adapts button labels automatically (`A/B/X/Y/LB/RB/LT/RT` vs `Cross/Circle/Square/Triangle/L1/R1/L2/R2` + DualShock **Touchpad Click**).
- **Full Keyboard & Mouse Remapping + Input Suppression**:
  - Map any key, mouse button (`LMB`, `RMB`, `MMB`, `Mouse 4`, `Mouse 5`), or **Mouse Wheel (`Up` / `Down`)** to gamepad buttons, triggers, D-pad, or stick directions.
  - Per-binding **Hold**, **Toggle**, and **Turbo** (1–30 Hz rapid-fire) modes.
  - **Shift Layers**: Hold a modifier key (`Mouse 4`, `LAlt`, etc.) for secondary bindings.
  - Enable **Suppress** per binding so games only see the virtual controller, edit inputs from the table dropdown, or click buttons on the **Controller Map** diagram to bind.
- **Mouse-to-Stick Aiming with Anti-Deadzone & ADS Sensitivity**:
  - Uses Windows Raw Input (`WM_INPUT`) relative deltas while suppressing the desktop cursor.
  - Configurable **Anti-Deadzone** boost, **Circular / Axial** deadzone shape, **X/Y Sensitivity**, **ADS Multiplier** (while holding `LT/L2`), **Response Curve**, **Smoothing / Decay**, and an interactive **Aim Test Pad** with live curve visualization.
- **Safety, Auto-Pause & System Tray / HUD**:
  - **Auto-Pause on Focus**: Automatically pause remapping when you `Alt + Tab` away from your game or Remote Play window and resume when you return.
  - Customizable toggle hotkey (defaults to **`Ctrl + Alt + End`**, with presets for `Ctrl + Alt + Backspace` and `F12`) plus **`Ctrl + Alt + Del`** Secure Desktop failsafe and **`Alt + Tab`** passthrough.
  - **Minimize to System Tray** and optional click-through **On-Screen HUD** status pill.
- **Live Virtual Controller Monitor & JSON Profiles**: Real-time Left/Right stick visualizers, LT/RT trigger bars, active button readout, and import/export JSON profiles under `%AppData%\VirtualPadMapper\profiles\`.

## Prerequisites

1. **Windows 10 / 11 (x64)**
2. **[ViGEmBus Driver](https://github.com/nefarius/ViGEmBus/releases/latest)** *(required to create virtual Xbox and DualShock devices)*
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
