# VirtualPadMapper

A lightweight **WPF** virtual gamepad remapper for Windows that translates physical **keyboard keys and mouse inputs** into a virtual **Xbox** or **DualShock** controller via **ViGEmBus** — and in **Advanced Mode**, supports reverse **Physical Controller → Keyboard & Mouse**, **Controller → Virtual Pad**, **Chords/Macros**, **Activators**, **Radial Menu**, and **Gyro Aiming**.

**[Documentation & Website](https://virtualpadmapper.github.io/)** • **[Download Latest Release](https://github.com/VirtualPadMapper/VirtualPadMapper/releases/latest)**

![VirtualPadMapper Main Window](docs/assets/screenshot-mappings.png)

## Basic Mode (Default)

The default **Basic** UI keeps the workspace clean and fast for everyday PC & Remote Play gaming:

- **Virtual Xbox & DualShock Switching**: Emulates Xbox (XInput) and DualShock hardware using `Nefarius.ViGEm.Client` inside a custom borderless **WPF `WindowChrome` Hardware Remapping Studio** (`UI: Basic` & `UI: Advanced`), adapting button labels automatically (`A/B/X/Y/LB/RB/LT/RT` vs `Cross/Circle/Square/Triangle/L1/R1/L2/R2` + DualShock **Touchpad Click**).
- **Profile Copy, Delete & `F1–F8` Quick-Switch**: Duplicate layouts with **Copy**, remove unwanted profiles with **Delete** (auto-recreating a clean `Default FPS` fallback if the last profile is deleted), and assign `F1–F8` hotkeys per profile to hot-swap profiles anytime, even while remapping is active.
- **Keyboard, Mouse & Scroll Wheel Remapping**: Map any key, mouse button (`LMB`, `RMB`, `MMB`, `Mouse 4`, `Mouse 5`), or **Mouse Wheel (`Up` / `Down`)** with **Press & Hold**, **Latch On/Off (Toggle)**, or **Rapid Fire (Turbo)** (`1–30 Hz`) modes, **Shift Layers**, and input suppression.
- **Interactive Controller Map**: Click any button on the Xbox / DualShock layout to bind or watch live inputs highlight.
- **Mouse-to-Stick Aiming, Manual Numeric Inputs & Draggable Curve**: Raw Input mouse aiming with **Anti-Deadzone** boost, **Circular / Axial** shaping, **ADS Multiplier** (while holding `LT/L2`), **Response Curve**, **Smoothing**, exact manual numeric entry boxes, and an interactive **Aim Test Pad** with draggable Anti-Deadzone floor and Response Curve handles.
- **Global Start/Stop Hotkeys, Safety, Auto-Pause & Tray / HUD**: Start remapping hands-free while idle via **`Ctrl + Alt + Home`** (customizable in **Safety & Focus**), stop anytime via **`Ctrl + Alt + End`** or the **`Ctrl + Alt + Del`** Secure Desktop failsafe, **Auto-Pause on Focus** (`Alt+Tab` pause/resume), **`Alt + Tab`** passthrough, **System Tray**, and click-through **On-Screen HUD**.

## Advanced Mode (Optional Toggle in Header)

Switch **UI Mode → Advanced** in the top header bar to reveal additional tabs and columns:

- **Physical Controller → Keyboard & Mouse (`Controller Input` tab)**: Use a real Xbox/XInput controller to drive Windows mouse cursor movement, WASD, keyboard keys, mouse clicks, and scroll wheel.
- **Physical Controller → Virtual Pad (`Controller Input` tab)**: Remap physical controller buttons, stick deadzones, and curves onto a virtual Xbox or DualShock controller with **Rumble/Vibration passthrough**.
- **Combos & Chords (`Combos & Chords` tab)**: Bind one key to simultaneous multi-button chords (e.g., `F → LB + RB`) or timed millisecond macro sequences.
- **Smart Activators, Partial Triggers & Ramp-Up**: Per-mapping **`SingleTap`**, **`DoubleTap`**, and **`LongPress`** activators, partial trigger **Depth** (`0.1–1.0`), and smooth WASD **Analog Ramp-Up** (`0–300 ms`).
- **On-Screen Radial Menu (`Radial Menu` tab)**: Hold a trigger (e.g., Middle Mouse) to pop up a translucent radial wheel around your cursor and pick from 8+ gamepad actions.
- **DualSense / DualShock Gyro Aiming (`Controller Input` tab)**: Read Sony HID gyroscope reports to steer Right Stick or Mouse Cursor while holding `LT/L2` or always on.
- **Multi-Device Selection & Auto-Detect (`Devices` tab)**: Choose which specific physical Keyboard, Mouse, XInput Controller slot (`#1–#4`), or HID Gyro Controller drives the profile — or click **Detect** and press/move that hardware device.

## Prerequisites

1. **Windows 10 / 11 (x64)**
2. **[ViGEmBus Driver](https://github.com/nefarius/ViGEmBus/releases/latest)** *(required to create virtual Xbox and DualShock devices)*
3. **[.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0)** *(if running the framework-dependent release executable)*

## Quick Start

1. Download `VirtualPadMapper-win-x64.exe` from the [Releases](../../releases) page (or build from source below).
2. Install **ViGEmBus** (if not already installed, the app displays a banner with a one-click download link).
3. Launch `VirtualPadMapper.exe` — it starts with a **Default FPS** profile (`WASD` → Left Stick, `R` → `X`, `Space` → `A`, `LMB`/`RMB` → `RT`/`LT`, Mouse → Right Stick with `18%` anti-deadzone).
4. Click **START REMAPPING** (or press **`Ctrl + Alt + Home`** while idle; press **`Ctrl + Alt + End`** anytime to stop).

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
