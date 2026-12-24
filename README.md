<div align="center">

<img src="assets/mascot/deputy-icon.png" width="140" alt="Cowboy Cooling icon: Deputy Degrees, a pixel-art cowboy with a fan badge on his hat">

# Cowboy Cooling

**Keeps an eye on your PC's temperatures, so you do not have to.**
*Keep it cool, partner.*

![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6)
![No install](https://img.shields.io/badge/install-none%20needed-2ea44f)
![Sends nothing](https://img.shields.io/badge/your%20data-stays%20on%20your%20PC-3FC1B0)
![Free](https://img.shields.io/badge/price-free-E3C99A)

</div>

<p align="center"><a href="https://github.com/bronzekneecap70/PixelPosse"><b>🔥 Part of the Pixel Posse</b></a>: eight free Windows helpers with pixel-art mascots. Get them all in one download.</p>

> [!WARNING]
> **This is a very early version.** Not all features are fully tested. Use Cowboy Cooling at your own risk, and be careful, especially with fan control. The Undo buttons are there to help, but do not count on them.

---

## 🤠 What is this?

Is your PC too hot? Is a fan stopped? Is that loud graphics card normal? Cowboy Cooling answers those questions in plain words.

It reads the temperature sensors of your CPU, graphics card, drives and motherboard, and gives each part one of four levels:

| Level | What it means |
|---|---|
| 🟢 **OK** | All good. |
| 🟡 **Warm** | Normal under load, but keep an eye on it. |
| 🟠 **Hot** | Higher than it should be. Cowboy Cooling tells you the common causes. |
| 🔴 **Danger** | Too hot. You get a Windows notice. |

The warning lines come from each part's own limit when the part reports one (for example the CPU's maximum temperature or the drive's warning temperature). If it does not, the program uses safe general lines. You can change every line yourself.

Your guide is **Deputy Degrees**, a pixel-art cowboy with a fan on his hat and an infrared temperature gun, and his horse **Chilly Filly**. Deputy tells you what he sees in short, plain sentences.

> **Cowboy Cooling reads and reports.** The only thing it can change is your fan speeds, and only after you click **Yes**. It never changes your BIOS, clocks, voltages, drivers, Windows or monitor settings.

---

## 🗺️ What you get

**Dashboard.** One card per part group (CPU, Graphics Card, Storage) with its temperature, level and a short line graph. A large **Temperature status** card in the sidebar shows the whole PC in one look.

**My Parts.** Your CPU, graphics card, RAM, motherboard, drives and fans, with names, speeds and sizes.

**All Sensors.** Every sensor the PC reports, with its value now, its lowest and its highest value.

**Alerts.** Hot and Danger events, shown as wanted posters. **Fix My Cooling** checks the values now for common problems (a stopped fan, a hot CPU that is not busy, poor airflow, a warm drive) and tells you the steps that fix them.

**History.** Graphs for the last hour, today and this week. **Snapshots** record one minute before and after you clean the PC or change a fan, then compare them line by line.

**Drive Health.** "Drive is healthy", "Check this drive" or "Drive reports problems", in plain words, from the drive's own SMART data. Works for NVMe drives, SATA SSDs and hard disks. Shows how much of an SSD's write life is used.

**Sheriff Badges.** Ten pixel badges for good habits, for example a full week without a Danger alert.

**Watch strip.** A small always-on-top strip with live temperatures, for when you play a game or run a long job.

**Rodeo Mode.** When a game runs, Cowboy Cooling records the temperatures and shows a short report after the game (Dashboard > Last Rodeo). It finds games by their install folder on your PC (Steam, Epic, GOG, Xbox, EA, Ubisoft, Battle.net, Riot and Rockstar). Nothing is sent. Turn it off in **Settings > Rodeo Mode**.

**Daily Roundup.** At the first start of a day, Deputy tells you the highest temperatures, the alerts and the game time of the day before (History > Daily Roundups).

**Dust Check.** Cowboy Cooling learns your calm temperatures day by day. When the PC slowly runs warmer over weeks (often dust), it tells you (Alerts > Fix My Cooling).

**Graphics Card stress test.** A short 3-minute load test that shows how well the card's cooling holds up (My Parts > Graphics Card). You must tick "I understand" first. It stops at once when the card gets Hot, when a card fan stops while the card is warm, when the temperature cannot be read, or when you press any key. It changes no settings.

### Fan control (optional)

Cowboy Cooling can suggest better fan speeds for your board fans and graphics card fans. It sets them only after you click **Yes**, and:

- it never goes under a safe minimum speed,
- **Undo** is always there,
- every fan goes to full speed when a part is Hot or in Danger,
- when you close the program (or if it crashes), every fan goes back to your BIOS settings. If you changed fans, the program asks first: keep the fan speeds in the tray, give the fans back to the BIOS, or show how to make the change in the BIOS yourself.

Some fans and some maker apps do not let other programs control fans. Then you see **Not supported here** and the steps to do it by hand.

---

## 🛡️ Admin rights

Cowboy Cooling starts **without** admin rights. Your graphics card and your NVMe drives work without them.

Windows lets only an admin program read the CPU temperature, the motherboard sensors and the health of SATA drives. When you want those, Cowboy Cooling explains why first, and then Windows asks you. If you say yes, it remembers your choice and asks Windows at each start. You can turn this off in **Settings > About**.

To read the CPU and motherboard, the sensor library uses the free, signed [PawnIO](https://pawnio.eu/) driver. If it is not on your PC, the CPU card offers **Install PawnIO**: after your click (and only when Online), Cowboy Cooling downloads the official setup from the PawnIO GitHub page, checks its Windows signature, and starts it. You click through the PawnIO setup yourself. Nothing is installed silently.

---

## 🌗 Light, dark and vertical monitors

- Click the **gear** (top left, next to Online), then **Display**, to choose **Same as Windows**, **Dark** ("Turquoise night") or **Light** ("Sagebrush day"). Cowboy Cooling only reads the Windows setting. It never changes it.
- On a vertical monitor (or any window that is taller than it is wide), the sidebar moves to the top and the dashboard shows one column with taller graphs.

## 🎃 Holiday costumes

Near Halloween, Christmas, New Year, Valentine's Day, St. Patrick's Day, Easter, 4th of July and Thanksgiving, Deputy and Chilly Filly wear costumes and Deputy has holiday sayings. It starts 7 days before the holiday and stops 1 day after it. Cowboy Cooling uses only your PC clock. Turn it off in **Settings > Mascot and Sounds**.

---

## 🔒 Privacy

Short version: **what happens on your PC stays on your PC.**

- ❌ No account, no ads, no tracking.
- ❌ It never sends your hardware info, your sensor values, your game list, your user name or your PC name.
- ✅ **You control the network with one button.** The button at the top left shows **Online** or **Offline**. Every new download starts **Offline**. When it is Offline, Cowboy Cooling makes no connections at all and uses its built-in temperature lines.
- ✅ Online, Cowboy Cooling connects only for these:

| Feature | What is sent |
|---|---|
| Check for updates | Nothing. It asks the relay for the newest version number. With **Update now**, it downloads the new CowboyCooling.exe and checks its SHA-256 before use. |
| Parts lists | Nothing. It downloads the public lists of CPU and graphics card limits and looks up your parts on your PC. |
| Install PawnIO | Nothing. It downloads the official PawnIO setup from GitHub, only after your click. |
| Report a Bug | Only what you type, plus (if you select the box) the last lines of the log. You see the full text before you click **Send**. |
| Request a Feature | Only what you type, plus the program version. |

The request relay does not store IP addresses or anything else about you.

**Logs:** Cowboy Cooling writes one small log file per day and deletes it after 7 days. The log has no user name and no PC name, and it stays on your PC. Click the **gear**, then **Open log folder**, to read it.

---

## 🚀 Get started

1. Open the [**Releases**](../../releases/latest) page and download **`CowboyCooling.exe`**.
2. Double-click it. You do not need to install anything.

**What's new?** See the [change log](CHANGELOG.md). Cowboy Cooling can also update itself: click the **gear**, then **About**, then **Check for updates**. The old version closes by itself after the update.

**Requirements:** Windows 10 or 11 (64-bit).

### First start: Chrome and Windows warnings

Cowboy Cooling is a small free program. It does not have a paid certificate, so Chrome and Windows do not know it yet. They show a warning the first time. The warning does not mean that the file is dangerous.

**Chrome says "CowboyCooling.exe isn't commonly downloaded"**

1. Open the downloads list (**Ctrl+J**) or click the download icon at the top right.
2. Click **⋮** (three dots) next to `CowboyCooling.exe`.
3. Click **Keep**. If Chrome asks again, click **Keep anyway**.

**Windows says "Windows protected your PC"**

1. Click **More info**.
2. Click **Run anyway**.

Windows asks only the first time for each version.

> Only do this for a copy that you got from the Releases page. Never run a copy from another website.

---

## 🛠️ Build it yourself

You need Windows, the .NET 10 SDK and Python 3 with Pillow.

```
cd assets
python make_art.py
cd ..
dotnet publish src/CowboyCooling.App -c Release -o out
```

`make_art.py` draws the pixel art, makes the icon and downloads the fonts. Tests:

```
dotnet run --project tests/CowboyCooling.Core.Tests
```

---

## ⚠️ Good to know

Temperature lines are guides, not promises. Sensors differ from board to board, and some parts report no temperature at all. All product names are trademarks of their owners. Cowboy Cooling has no connection to any hardware company.

**Credits:**
- Sensors: [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) (MPL-2.0).
- Graphics card load: [Vortice.Windows](https://github.com/amerkoleci/Vortice.Windows) (MIT).
- Fonts: [Rye](https://fonts.google.com/specimen/Rye) and [Zilla Slab](https://fonts.google.com/specimen/Zilla+Slab), SIL Open Font License 1.1 (the license texts are built into the program).

---

## 💬 A note from the creator

This program is part of the Pixel Posse, a side project I built to make game settings and everyday PC problems easier to figure out.

A heads-up: I don't have the time to learn all of this on my own, so AI helped write the code. If that's not for you, this is your warning.

This is my first time making something like this, so please be careful. Read what the program tells you before you click, and don't push any changes you're unsure about.

If something could be easier, please send a **Request a Feature**. Your idea might help you and a lot of other people too. If something goes wrong, please send a **Report a Bug** so I can track it down and fix it. You'll find both in the gear menu.

Thanks for giving the posse a try!

<div align="center">

*Cool as a cactus.* 🌵

</div>
