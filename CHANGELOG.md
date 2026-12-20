# CitizenFFB releases

## 0.4.0

The dark dashboard saves separate SCM and NAV effect strengths and follows the reported flight mode. Export and import both profiles as JSON. Optional fire button settings moved to Advanced.

## 0.3.1

NAV mode suppresses gunfire recoil and firing lights, including held pulses and bound triggers. The dashboard shows the reported mode. Apply a shared strength while live, check how many effects changed and undo the last batch edit.

## 0.3.0

The dashboard now reconnects after interrupted telemetry, shows active vibration sources, and can mute vibration independently. Set all 18 effects to a common strength and undo the change. Quantum spool vibration now requires increasing progress. Very small hull and shield changes no longer generate repeated impacts.

## 0.2.1

Removed the live packet counter. Added a local rotating debug log and an Open logs button.

## 0.2.0

Added global motor strength, optional controller trigger fallback for gunfire vibration and RGB, short recoil pulses and a live source indicator.

## 0.1.1

Start DirectInput effects at their requested strength and renew short effects less often. Keep the last driver playback report after each offline test. Show MOZA's FFB enable flag when available on the Lighting tab.

## 0.1.0

First versioned Windows build. The dashboard opens without a console window. The title bar, Windows file properties and `--version` show the release version.

Includes Star Citizen telemetry, MOZA AB6 force feedback, device selection, ship and atmosphere profiles, configurable event lighting and offline tests.
