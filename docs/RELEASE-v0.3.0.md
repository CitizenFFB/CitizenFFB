# CitizenFFB v0.3.0 · Windows x64 preview

Download **CitizenFFB-v0.3.0-win-x64-DirectInput.zip** under Assets. Extract the entire archive and run **CitizenFFB.exe**. This unsigned Windows x64 preview includes the .NET runtime. For RGB, follow the README to build with the separately obtained MOZA SDK. The public ZIP contains no MOZA binaries.

### Changes

* Monitor and live FFB reconnect automatically after a temporary interruption. Output pauses until fresh data arrives. Press Stop or F12 to cancel. If the passphrase changes, enter the new one.
* While stopped, choose 5–25% and click **Set all 18** to set every effect, including disabled ones. Undo restores the previous values. Click Save settings to persist changes.
* The vibration line shows which effects are contributing. Mute vibration temporarily silences the periodic channels while keeping resistance, spring, damping and RGB.
* Partial quantum charge no longer rumbles indefinitely when progress stops. Hull and shield drops below 0.1 percentage points per frame are ignored to reduce noise. This can also filter out very small hits.

Start with low strength, hold the grip and test one effect at a time. Automatic reconnection can resume forces without another click. Existing settings are retained.
