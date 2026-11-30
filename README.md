# Cowboy Cooling

A free, portable Windows program that shows your PC parts and their temperatures,
and warns you when a part gets too hot. Deputy Degrees and his horse Chilly Filly watch your PC "town".

Not released yet.

- Reads and reports only. It never changes fan, clock, voltage, BIOS, driver or Windows settings.
- Sends nothing about your PC. No hardware data, no user name, no PC name. Every new copy starts Offline.
- Offline it uses general temperature ranges (`data/temps/general.json`, built in). Online it downloads the
  parts lists (`data/temps/parts/`) and looks up your parts on your PC.
- Sensors: LibreHardwareMonitor (MPL-2.0). Graphics card stress test: Vortice.Windows (MIT). The CPU temperature needs admin rights; the program asks one time.

## Build (Windows, .NET 8 SDK)

```
python assets/make_art.py
dotnet publish src/CowboyCooling.App -c Release -o out
```

`make_art.py` draws the pixel art, makes the icon and downloads the title font (Rye, SIL Open Font License 1.1).

## Tests

```
cd tests/CowboyCooling.Core.Tests
dotnet run
```
