<p align="center">
  <img src="docs/citizenffb.png" width="144" height="144" alt="CitizenFFB joystick and feedback arcs">
</p>

<h1 align="center">CitizenFFB</h1>

**Force feedback for Star Citizen on the MOZA AB6.** CitizenFFB reads the game’s local telemetry and translates it into joystick resistance, damping, vibration and optional RGB alerts. It runs on Windows x64 alongside the game. No Stream Deck is required.

[User guide](docs/USER_GUIDE.md) · [Release notes](docs/RELEASE-v0.4.0.md) · [Changelog](CHANGELOG.md) · [Privacy](PRIVACY.md) · [Contributing](CONTRIBUTING.md)

## What you can feel

| In flight | At the stick |
| --- | --- |
| Pitch, roll or yaw inputs | Adjustable friction and damping from the game’s force feedback fields |
| Faster atmospheric flight | A stronger centering spring as air density and speed increase |
| Boost, gunfire and stall warnings | Distinct vibration cues, with an optional trigger binding for missing gunfire data |
| Landing, gear changes and quantum travel | Short pulses and transition effects |
| Shield or hull loss | Impact cues inferred from changes in reported levels |

Tune **18 effects** independently, adjust global strength, and preview different ship sizes and atmospheric densities offline. The [ship catalog](Ships.csv) maps 281 class and variant identifiers to four editable size profiles. Optional lighting supports 13 events with independent base and grip colors.

## Windows download

Open the [v0.4.0 preview](https://github.com/CitizenFFB/CitizenFFB/releases/tag/v0.4.0) and download **CitizenFFB-v0.4.0-win-x64-DirectInput.zip**. Extract it and run **CitizenFFB.exe**. This unsigned Windows x64 build includes the runtime. RGB requires a personal build with the optional MOZA SDK.

## Build the Windows preview

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) on Windows x64. Extract the source archive, then open PowerShell in the folder containing `CitizenFFB.csproj`.

```powershell
.\build.ps1
```

The script restores dependencies, publishes a self-contained Windows executable and runs the offline checks. Launch **release\CitizenFFB.exe** or **Start.cmd**. The checks do not activate the motors.

If scripts are disabled, run the commands directly.

```powershell
dotnet publish CitizenFFB.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o release
& .\release\CitizenFFB.exe --test | Out-Host
```

**Optional RGB** requires the [MOZA Flight SDK](https://mozaracing.com/pages/sdk) 1.0.0.6. For a personal build, copy its `x64-release/bin/MOZA_SDK.dll` to `vendor/MOZA_SDK.dll` before building. The default source build includes DirectInput support and omits MOZA’s proprietary library.

## First flight

1. Secure the base, calibrate in MOZA Cockpit and select **DirectInput**. Turn **Disable Force Feedback** off. Start with low overall force and hold the grip. Keep the power switch accessible.
2. Open CitizenFFB. If prompted, choose the FFB-capable AB6 under **Devices**. Try a two-second **Stick shaker** test at 5% before starting the game. **Stop** or holding **F12** ends playback.
3. In Star Citizen, go to **Options → Comms, FOIP, VR & Head Tracking**. Set **Local Services Access** to **Local Only** and **Game Telemetry** to **Yes**. Leave **Game Telemetry Actions** off.
4. Enter the game’s telemetry passphrase in CitizenFFB and select **Monitor**. Check for **SC · Receiving** while piloting. Monitor leaves motors off.
5. Click **Stop**, choose roll or yaw for the horizontal axis, then select **Start live FFB**. Check that the game still receives joystick input. If it does not, stop the bridge.

## Limits and troubleshooting

* Effects can add together. The 25% limit applies to each mixed channel. It does not cap total torque.
* If a weapon produces no input, try **Advanced → Learn trigger**. The fallback can also respond during cooldown or dry fire.
* Ship size is a catalog estimate. Unknown classes start at Medium. Shield power changes can resemble damage. A reported drop to zero health is only an estimate of destruction.
* The client targets [RSI SDK 5.0.4](https://developers.robertsspaceindustries.com/sc/sdk/5.0.0/download/). Changes to game telemetry, firmware or drivers can affect behavior. See the [user guide](docs/USER_GUIDE.md) for device selection, lighting and diagnostics.

## Privacy, support and licensing

CitizenFFB reads the [local telemetry service](https://developers.robertsspaceindustries.com/sc/sdk/5.0.0/telemetry/) on `127.0.0.1:2942`. It sends no gameplay commands. Settings and rotating diagnostics stay on the PC. The passphrase is excluded from both. Read the [privacy guide](PRIVACY.md) before use.

For setup help or general privacy questions, contact maintainers through repository Issues. Keep logs and credentials private. See [security reporting](SECURITY.md) for sensitive issues.

Original code is licensed under [MIT](LICENSE). The telemetry schema and external materials have [separate terms](THIRD_PARTY.md). Keep the Star Citizen integration free and non-commercial.

CitizenFFB is an unofficial community project. It is independent of and neither endorsed nor supported by RSI, Cloud Imperium Games or MOZA.
