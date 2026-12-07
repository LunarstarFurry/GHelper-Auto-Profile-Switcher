# G-Helper Auto Profile Switcher

A lightweight Windows application that automatically switches [G-Helper](https://github.com/seerge/g-helper) profiles based on the currently running processes.

## Features
- **Automatic Profile Switching:** Seamlessly switch to a specific G-Helper profile (e.g., Turbo, Balanced, Eco) when a designated application (like a game) is running.
- **Process Detection:** Periodically scans running processes to apply the correct profile.
- **System Tray Integration:** Runs quietly in the background, accessible via the system tray.
- **Start with Windows:** Easily configure the app to launch automatically when you boot your PC.
- **Simple UI:** Add, remove, and manage your app profiles with an intuitive graphical interface.
- **Pause Timer:** Allow to Temporary / Permanatly pause the agent from working without closing it
- **Live State File:** Atomically writes `%APPDATA%\GHelperAutoProfileSwitcher\state.json` whenever the matched profile, mode, or pause state changes so external tools (like LunarSense) can read the active profile without polling Windows processes.

## Requirements
- Windows OS
- .NET 10.0 Desktop Runtime
- [G-Helper](https://github.com/seerge/g-helper) installed and running.

## Installation
1. Go to the [Releases](../../releases) page.
2. Download the latest version.
3. Extract the files and run `GHelperAutoProfileSwitcher.exe`.

## Building from Source
To build the project yourself:

1. Clone the repository:
   ```bash
   git clone https://github.com/Lunarstar/GHelper-Auto-Profile-Switcher.git
   ```
2. Open the project in Visual Studio or use the .NET CLI:
   ```bash
   dotnet build --configuration Release
   ```
3. The executable will be located in the `bin/Release/net10.0-windows/` folder.

## Usage
1. Launch the application.
2. Click **Add Current App** to select a currently running application and assign a target mode (e.g., Turbo, Silent, Balanced).
3. Check the **Start with Windows** option to ensure it runs continuously in the background.
4. Minimize the application to the system tray to keep it out of the way.

## Live State File (External Tools)
External tools can read the currently matched profile and mode from:
```text
%APPDATA%\GHelperAutoProfileSwitcher\state.json
```

The file is written atomically (`state.json.tmp` -> `state.json`) **only when the matched state, mode, or pause state changes** (zero per-tick disk I/O), and is reset to `"matched": false` when the app exits.

```json
{
  "matched": true,
  "profile_name": "VRChat",
  "process_name": "VRChat.exe",
  "mode": "Turbo",
  "paused": false,
  "updated_at": "2026-12-07T11:40:00Z"
}
```

When no profile is matched, `"matched"` is `false`, `"profile_name"` and `"process_name"` are `""`, and `"mode"` reflects the current/default mode.

## ScreenShots
<img width="734" height="555" alt="image" src="https://github.com/user-attachments/assets/6bb8905e-22fd-43d8-94c6-1fd8c360632e" />

<img width="734" height="555" alt="image" src="https://github.com/user-attachments/assets/6c6967ad-754c-413b-a30e-1ad01056efd4" />



## Thx Gemini! : D

## License
MIT License
