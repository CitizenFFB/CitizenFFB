# CitizenFFB user guide

[Build instructions](../README.md) · [Privacy](../PRIVACY.md)

The SC badge says Receiving when fresh data arrives, even when the current frame has no force signals. A stalled stream times out. The AB6 badge checks DirectInput every second. Input acquired confirms the app can read the device. Neither check measures physical motor output.

## Effect profiles and files

While stopped, choose **SCM** or **NAV** under **Effect profile** to edit and test its 18 strengths. Both start with your previous settings. Monitor and live flight follow telemetry automatically. SCM is the fallback for other or unknown modes. Bulk edits affect only the displayed profile. Master strength, ship and atmosphere scaling, yaw and lighting are shared.

**Save settings** remembers both profiles on this PC. While stopped, use **Export** to save both profiles and shared tuning to a JSON file. **Import** replaces the current tuning. Save settings to keep the imported values after restart. The passphrase, device selection and trigger binding stay out of portable files.

Leave the fire button unassigned if the Gunfire meter responds when firing in SCM. If telemetry misses shots, use **Advanced → Learn trigger**. A bound button can generate recoil even when the weapon cannot fire. Use **Clear binding** to return to telemetry alone.

## Connection and vibration controls

Monitor and live mode automatically reconnect after a timeout or a temporary connection error. The GUI clears feedback, event history and lighting requests during the interruption. The selected mode resumes when fresh telemetry returns. Retries back off from one to fifteen seconds. Stop or F12 cancels retries. A rejected passphrase stops the connection until you enter a valid one.

Choose 5–25% and click **Apply 5% to all effects**. The button displays your chosen percentage. This immediately replaces every effect slider, including zeros, even during live flight. **Undo** restores the previous mix. **Save settings** keeps the change. Master strength is a separate multiplier. Start low because simultaneous effects add together.

When telemetry reports NAV, CitizenFFB clears gunfire recoil and firing lights even if the trigger is held. Other vibration sources remain active. Check the vibration readout to identify them.

The vibration line names the active periodic effects across all tabs. Monitor previews the same sources without motor output. **Mute vibration** silences the two vibration channels for this session while keeping friction, damping, centering and RGB. If a shake remains with vibration muted, isolate Air stiffness, Engine resistance and the base's own settings. If it disappears, set the indicated effect slider to zero and retest.

## First flight

1. Secure the base and calibrate it in MOZA Cockpit. Use a separate DirectInput preset with low overall force. Keep some hardware centering if desired. Close other FFB utilities. Check that joy.cpl lists MOZA AB6.
2. In Star Citizen open Options → Comms, FOIP, VR & Head Tracking. Set Local Services Access to Local Only and Game Telemetry to Yes. Leave Game Telemetry Actions off. Note the Game Telemetry Passphrase.
3. Open CitizenFFB.exe. Enter the passphrase and click Monitor. The app only sends it to 127.0.0.1 port 2942 and does not save it. In a ship, maneuver and fire. The input meters show the game signals before scaling. A learned trigger can also supply recoil.
4. Click Stop. Choose roll or yaw to match your horizontal binding. Vertical is pitch. Start at 5% per effect. Keep a hand on the grip and the base power switch accessible. Click Start live FFB. Verify the stick still controls the game. Hold F12 or click Stop to release the device. If forces behave unexpectedly, turn off the base.

## Gunfire and global strength

With playback stopped, open Advanced → Learn trigger. Release the trigger and press it once on the controller used in game. Check the device and button, then Save settings. If the game sends no gunfire level, the binding supplies full input to the Gunfire slider and lighting event while flying a ship. This also responds during cooldown or dry fire. Clear binding returns to telemetry only. Short signals last at least 160 ms. Monitor shows the source without driving motors.

Global strength scales live and test motor output from 0 to 150% before the existing channel caps. It defaults to 100%. Zero mutes motor effects while leaving RGB and meters active. Start with Gunfire at 5% and low global strength.

## Optional RGB lighting

The Lighting tab uses the [MOZA Flight SDK](https://mozaracing.com/pages/sdk) 1.0.0.6 x64 when installed for the build. MOZA recommends Device Service 1.1.0.0 or later. Use a saved Cockpit preset with static lighting and visible brightness. Select the AB6 and/or grip and click Enable RGB. Enable it again after restarting CitizenFFB. Check for a positive zone count before using Test LEDs. Each lighting test lasts 1.5 seconds and sends no motor effects.

While stopped, scroll through the 13 events and click the Base color or Grip color swatch to choose a color. Each button shows its RGB hex value. Uncheck events to skip them during flight. Test LEDs previews the chosen pair for 1.5 seconds even if the event is unchecked. Reset colors restores the default palette and enables all events. Click Save settings to keep changes between sessions. RGB output itself remains opt-in each launch.

Monitor and Start live FFB both drive the LEDs. The first active checked row wins. Defaults include red for hull damage or zero health, red-orange for shield loss, amber for shaker or high G, purple for quantum, blue for boost, gold for gunfire, green for touchdown or gear lock and cyan for VTOL lock. Lights follow raw telemetry regardless of motor gain. Normal flight, Stop, and closing the app request the original colors. If interrupted, reload your saved Cockpit preset.

RGB discovery is independent of DirectInput. The SDK must expose a single matching flight base or stick and readable RGB parameters. Base control uses all-strip RGB or lighting groups, and grip control uses J03 status and button RGB. Unsupported zones are skipped. Zero zones means the SDK could not read a compatible color. The app does not alter brightness, lighting mode or FFB through this SDK. Hardware compatibility has not been verified.

## No movement during a shaker test

Use DirectInput mode in MOZA Cockpit. Check that game force feedback gain and overall intensity are above zero. Hold the grip and start with a low slider setting. The green meter shows simulated input. After the test, read the last driver sample for requested output, DirectInput device gain, effect playback state and device flags. Playing is a driver report, not a measurement of torque. When base lighting connects, the Lighting tab also reads the MOZA FFB enable flag if available. It does not change it.

## Multiple AB6 entries

Open Devices to see each Windows instance ID, axis count and FFB support. Automatic mode picks the only AB6 reporting FFB and two or more axes. If several qualify, select one in Devices, click Use device, then Save settings. A missing saved ID will require manual reselection. vJoy devices are excluded. No driver removal is required.

## Offline tests

Only step 1 is needed. Launch the app, click Refresh after connecting the AB6, then click Test on any row. The app sends full simulated input to that row alone, scaled by its slider. Each test lasts two seconds and stops early if the window loses focus. Move the stick during resistance and damping tests. Click Stop before switching between live and offline modes.

Adjust the sliders during operation. Zero mutes that channel. Save settings stores all 18 strengths and the axis choice in `%LOCALAPPDATA%\CitizenFFB\settings.json`. The previous console controls remain available with `release\CitizenFFB.exe --console`.

## What you feel in flight

| Game signal | Stick response |
| --- | --- |
| Roll or yaw resistance | Friction when moving sideways |
| Pitch resistance | Friction when moving forward or back |
| Roll or yaw damping | More drag during faster sideways movements |
| Pitch damping | More drag during faster forward or backward movements |
| Gunfire intensity | Vertical vibration while the game reports recoil |
| Stick shaker intensity | Sideways vibration when the game signals a stall risk or dangerous flight condition |

These six use the game's feedback fields. The GUI also synthesizes the following effects from spaceship telemetry. The legacy console mode supports only the original six.

| Effect | Trigger and response |
| --- | --- |
| Boost | Engaged thrusters produce sideways rumble proportional to boost output. |
| Air stiffness | A centering spring increases with density × speed². Full slider strength at 200 m/s in 1.225 kg/m³. Game speed approximates airspeed. |
| High G | Extra friction above 1 G, reaching full strength at 6 G. |
| Engine resistance | Added friction while powered, fading over 0.9 seconds after shutdown. Set to zero to avoid steady friction. |
| Gear and VTOL | Separate pulses when each finishes deploying or retracting. |
| Hull loss | Horizontal pulse on a health decrease. Damage direction and cause are unknown. |
| Shield loss | Pulse on a shield level drop. Four-face ships use sideways vibration for dominant side loss, otherwise vertical. Power or mode changes may mimic damage. |
| Touchdown | Airborne to landed transition, scaled by the preceding descent rate. |
| Quantum spool | Rising rumble during partial spool in idle or aligning states. Stops after 250 ms without progress. |
| Quantum entry / exit | Kick when entering or leaving travel. |
| Zero health | Decaying pulse when reported positive health reaches zero. This is a destruction estimate. Missing telemetry or leaving a seat never counts as destruction. |

## Ship and atmosphere profiles

Enter Monitor while piloting. Ship & atmosphere automatically selects a size from Ships.csv by internal class name, ignoring case. Choose a different size and press Save settings to override the catalog. Unknown classes start at Medium. Small, Medium, Large and Capital default to 85%, 100%, 115% and 125%.

Catalog snapshot, 19 December 2026. The [Star Citizen Wiki vehicle API](https://api.star-citizen.wiki/api/v2/vehicles) supplied 262 spaceship entries from 4.10.3. [FleetYards](https://api.fleetyards.net/v1/models) supplied two more identifiers. [EverArk's 5.0.0 additions](https://everark-sc.com/en/news/game-data-5-0-0-live-13468618) supplied 17 more ship entries, using class names inferred from URL slugs. Entries include special editions, NPC, display and mission variants. These are not 281 distinct flyable models. Newer or renamed classes may need overrides.

Snubs use Small. Missing sizes inherit a matching base model where possible. Otherwise numeric size classes 1–2 use Small, 3 Medium, 4–5 Large and 6+ Capital. The Basis column records the source or estimate. This unofficial project is not affiliated with Cloud Imperium Games. Star Citizen and related names belong to their respective owners.

Space defaults to 90% and full atmosphere to 110%. The multiplier blends linearly using external atmospheric density from zero to the configurable full-density point (default 1.225 kg/m³), then multiplies by the size percentage. Missing density counts as zero. The live status shows the combined multiplier. The air spring also depends directly on density. Offline tests simulate individual inputs and apply the preview density and size multipliers, so the spring test works even with preview density zero.

Resistance drives DirectInput friction, damping drives a damper. Vertical vibration runs at 25 Hz and horizontal vibration at 12.5 Hz. Each mixed channel caps at 25%. Different effects can add together, so this is not a total torque limit. Requests last 250 ms. Missing native feedback clears those six inputs. Vehicle effects can still run independently. After 300 ms without a fresh frame, the GUI pauses output and retries. The legacy console mode exits on timeout.

If acquisition fails, close competing controller tools and try starting the bridge before launching the game. DirectInput requires exclusive acquisition for effects. If the game loses joystick input, quit the bridge. Hardware and driver compatibility have not been verified. If a driver rejects any required effect the bridge stops.

## Debugging

The GUI automatically logs locally. Click Open logs for `%LOCALAPPDATA%\CitizenFFB\Logs\CitizenFFB.log`. Keep telemetry local. Describe errors without uploading logs. Settings and rotating logs remain in %LOCALAPPDATA%\CitizenFFB until overwritten or deleted. Close the app and delete that folder to clear them. A previous log is retained when the current file reaches 2 MiB. The app never uploads logs.

The log captures connection changes, ship class, selected device ID prefix, mapped trigger state, native gunfire, recoil source, motor requests, RGB events and errors. Samples are recorded once a second during playback and when key states change. The native gunfire range is 0–1. Mixed motor requests use DirectInput units where 10000 is full scale. Missing means the game supplied no feedback frame. The log excludes the passphrase and raw packets.
