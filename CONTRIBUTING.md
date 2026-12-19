# Contributing to CitizenFFB

Start with a small change and describe the behavior you expect. For a new effect, explain the SDK signal, its units, when the effect starts and how it stops. For a ship correction, give the class identifier, proposed size and a public source.

## Build and check

Use Windows x64 with the .NET 10 SDK. Run `./build.ps1` from PowerShell in the repository root. The script builds and runs the offline checks. No game or AB6 is required. Install the optional MOZA library only for local RGB work.

* Add synthetic frames to FlightChecks.cs when changing telemetry behavior. Cover missing fields, switching ships and returning to zero.
* Keep motor requests finite. Preserve Stop, F12, the stale-stream timeout and per-channel limits. Document any changes to default force.
* Keep the client read-only and local. Never add real telemetry, passphrases, hardware IDs or personal paths to test fixtures.
* State which checks passed and distinguish simulation from hardware testing. For hardware issues, report firmware, app version and the exact steps you tried.

Update the user guide and changelog for visible changes. Submit original contributions under the [MIT license](LICENSE). Follow the [third-party terms](THIRD_PARTY.md) for upstream material. Keep proprietary DLLs, SDK archives, logs and generated builds out of pull requests.
