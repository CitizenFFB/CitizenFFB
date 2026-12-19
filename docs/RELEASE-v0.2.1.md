# CitizenFFB v0.2.1 · Windows x64 preview

CitizenFFB brings Star Citizen telemetry to the MOZA AB6. Tune resistance and damping, feel boost and touchdown, and test individual effects before launching the game.

### In this release

* A simpler connection indicator and local rotating diagnostics.
* 18 adjustable effects, 13 optional lighting events and a global strength control.
* Ship-size profiles with atmospheric density scaling.
* Optional trigger fallback when Star Citizen reports no gunfire intensity.

### Getting started

Download the source ZIP, extract it and follow the README using Windows x64 and the .NET 10 SDK. The default build uses DirectInput. RGB requires a separate MOZA Flight SDK installation at build time. No MOZA binaries are included in the source archive.

Secure the base, turn off **Disable Force Feedback** in Cockpit, and start with low force. Hold F12 to stop. Test in Monitor before enabling motors.

### Known limitations

Weapon input can trigger recoil during dry fire. Shield and hull effects infer impacts from level changes. Some ships and driver combinations may need manual configuration. Automated checks use simulated input.

This free community integration is independent and neither endorsed nor supported by RSI, Cloud Imperium Games or MOZA. See the included licenses and third-party notices.
