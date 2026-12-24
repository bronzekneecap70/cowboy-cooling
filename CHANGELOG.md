# Change log

## 1.1.3

- Now built on .NET 10, Microsoft's current long-term version, so it gets Windows security fixes again (support for .NET 8 ended in November 2026).

## 1.1.2

Security fix.

- Install PawnIO: the downloaded setup goes into a new folder with a random name and stays locked from the signature check until Windows starts it. Before, another program on the PC could swap the checked file in that short time, and with admin rights on, the swapped file would start with admin rights.
- Install PawnIO: the signer check compares the organization name exactly (before, a longer name that starts with "namazso" also passed).

## 1.1.1

Fixes after a full review.

- Intel CPUs: the warning lines use the real CPU limit (core temperature + distance to TjMax). Before, the distance was taken as the limit, which gave a false Danger and full fan speed under load.
- Fix My Cooling checks the Graphics Card, not the graphics in the CPU (fan stopped, hot under load, hot spot).
- One missing sensor reading keeps the last level for up to 10 seconds. A Hot or Danger part no longer drops to OK for one tick (fans stay at full speed, no repeated alerts).
- Rodeo Mode: a session that spans sleep ends at its last reading.
- Snapshots: the page shows the result when the snapshot is done.
- The update button works again after a failed update. The error no longer says "Nothing was changed" when the new version is already in place.
- PawnIO installed while Cowboy Cooling runs with admin rights: the CPU card offers a restart.
- Report a Bug: Cancel waits until the report is sent (no error pop-up).

## 1.1.0

- New: Rodeo Mode, Graphics Card stress test, Daily Roundup and Dust Check (they were "Coming soon" in 1.0).
- New: four more Sheriff Badges to earn.
- New: a "What's New" pop-up after each update.
- Stress test: it watches the same card that it loads (graphics in the CPU is left out), it has its own safety timer and time limit, any key stops it (also in other windows), and the result pop-up no longer pauses the sensors.
- Rodeo Mode: tools like Lossless Scaling, Wallpaper Engine and SteamVR do not count as games; sleep ends a session; a change to another game starts a new session.
- Dust Check works at every update speed.

## 1.0.1

Fixes after a full review.

- Fan safety: before an update, a restart with admin rights, or a Windows log off, the fans go back to the BIOS first (no close pop-up in the way).
- Fan safety: each graphics card fan follows its own card. The graphics in the CPU no longer steer the card fans.
- The fan curve pop-up now says that a liquid cooler pump is found by its name only.
- Clicks and hover texts are no longer lost when the page updates each second.
- A sensor that cannot be read no longer gives a pop-up each second. Cowboy Cooling writes it to the log and keeps going.
- Only one copy runs at a time. A second start shows the copy that already runs (also from the tray).
- Self-update: a time limit for the full download, a clear message when Windows does not start the new version, and the clean-up also works after a restart with admin rights.
- A damaged parts list download is refused and the older list stays.
- The Watch Strip opens on a screen again when a second monitor was removed.

## 1.0.0

First public version.

- Dashboard with a Temperature status card, part groups (CPU, Graphics Card, Storage) and live graphs.
- My Parts, All Sensors, Alerts with wanted posters and Fix My Cooling.
- History: last hour, today, this week, and Before-and-After Snapshots.
- Drive Health for NVMe, SATA SSDs and hard disks, in plain words.
- Sheriff Badges.
- Optional fan control, only after you click Yes, with Undo and a safe minimum. Fans go back to the BIOS when the program closes.
- Watch strip: small always-on-top live temperatures.
- Light and dark theme, vertical layout, holiday costumes.
- Self-update: Settings > About > Check for updates. The old version closes by itself.
- Coming soon (next update): Rodeo Mode, graphics card stress test, Daily Roundup, Dust Check.
