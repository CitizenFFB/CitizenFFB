# Local data and privacy

CitizenFFB uses the game's loopback telemetry service at 127.0.0.1 port 2942. The GUI sends your passphrase to that service for authentication and keeps it in memory while entered. The program does not save it in settings or the debug log. It sends no gameplay commands.

The app reads local controller information to select the AB6. Trigger learning watches connected game controllers while the learning dialog is open. A saved trigger binding contains a device name, instance ID and button number. Force commands go to DirectInput. If enabled, RGB requests go to the local MOZA Device Service.

| Location under `%LOCALAPPDATA%\CitizenFFB` | Purpose and retention |
| --- | --- |
| `settings.json` | Saved effects, profiles, ship overrides, device choices and colors. Kept until overwritten or deleted. |
| `Logs\CitizenFFB.log` | Timestamped diagnostics including ship class, a device ID prefix, trigger state, effect requests, RGB events and connection errors. |
| `Logs\CitizenFFB.previous.log` | One previous log retained when the active log reaches roughly 2 MiB. |

Close CitizenFFB and delete the folder to clear local settings and logs. The app does not send analytics or upload logs. Keep game data local. When asking for help, describe the symptom and use synthetic examples. Separate software such as MOZA Cockpit has its own privacy practices.

For general privacy questions, contact maintainers via repository Issues without personal details. For confidential security concerns see [SECURITY.md](SECURITY.md).
