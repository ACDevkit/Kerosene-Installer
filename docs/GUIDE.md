# Using Kerosene Installer

Kerosene Installer sets up [Kerosene](https://github.com/ACDevkit/Kerosene) and ViceHook for GTA VI offline story mode. It also adds addons and themes to a copy you already have, and updates, repairs or removes Kerosene. It looks up the latest Kerosene release each time it opens and installs that one. Both official packages of a recent release are built in too, so a fresh install also works offline.

The installer runs as your Windows user, with no administrator prompt. It needs Windows 10 or 11 (x64) and .NET Framework 4.8, which Windows already includes.

To try the installer without touching your PC, open `Kerosene-Installer.html` in a browser. It runs the same flow on example folders, and **Scenarios** shows updates, repairs, a running game, a loader conflict and an interrupted install.

![Kerosene Installer's first page: the emulators found on this PC and what to do next](preview.png)

The sidebar shows real panels of Kerosene's menu drifting slowly, like the Workshop's header on kerosene.gg. They stop when Windows' **Show animations** setting is off, and while the installer is in the background or busy.

## Check your download

The EXE is signed: right-click it and choose **Properties > Digital Signatures**. Windows can still show a warning while a release is new.

Each release also has a file of SHA-256 checksums. In PowerShell, compare it with:

```powershell
Get-FileHash .\Kerosene-Installer.exe
```

## What it connects to

- **GitHub**, for the latest Kerosene, ViceHook and Kerosene Installer releases.
- **kerosene.gg**, only when you open the Workshop.

It sends nothing about you or your PC beyond the request itself, and has no telemetry.

## Keep it as an app

The EXE works on its own, from any folder. The first time you open it, it also offers to stay on your PC. Choose **Add to Start menu**, or do it later from **Help**, and it becomes a normal Windows app:

- it's in the Start menu, so Windows Search finds it when you type "Kerosene", and you can pin it;
- it's in **Settings > Apps > Installed apps**, where you uninstall it. Kerosene stays in your emulators, and the installer's backups stay too.

It's copied to `%LOCALAPPDATA%\Programs\Kerosene Installer`, for your account only and with no administrator prompt. You can delete the download afterwards. Opening a newer download also updates the app on your PC.

The installer is for Windows only. On Linux, use `install.sh` from the [Kerosene release](https://github.com/ACDevkit/Kerosene/releases/latest).

## Keep the installer up to date

When a newer Kerosene Installer is out, a download icon appears beside **?** at the top of the window. Nothing pops up, and nothing is downloaded until you choose it. **Update and restart** then does the rest:

1. It downloads the new version from [this repository's releases](https://github.com/ACDevkit/Kerosene-Installer/releases).
2. It checks the file against the release's published SHA-256 and GitHub's own digest. If your copy is signed, the new one has to be signed by the same publisher.
3. It puts the new version in the old one's place, wherever you keep the EXE, and opens it.

The old version is kept until the new one says it's running. If the new one doesn't start, the old one goes back and the installer says so. If GitHub can't be reached when the installer opens, nothing is shown.

## Install

1. Close the game and your emulator.
2. Run `Kerosene-Installer.exe`. The first page, **Your emulators**, lists every emulator the installer found and where each stands. Open one to see its folder, version, key and Workshop items, and everything you can do with it.
3. Choose **Install** on an emulator's row, or **Install Kerosene** to set up several at once, and accept the licences.
4. Pick one or more emulators. If yours is missing, paste its folder or choose **Browse…** and pick the folder you start the game from.
5. Add addons or themes if you like, and choose whether Kerosene checks for updates.
6. Check the review: what the installer does to each emulator, every warning, and the full list of files. Then choose **Install**.
7. Start the game as usual. The last page shows the key for each emulator. For LARP and VODKA it's **F4**. On a controller, press **RB** and **D-pad left** together (PlayStation: **R1** and **Left**).

A copy that already has Kerosene is updated or repaired instead, and the button says so. If you play a custom build of `Kerosene.asi`, back it up first. The installer puts in the official release and warns before replacing a build it doesn't recognise.

The installer recognises:
- LARP and its common variants, VODKA, VODKA-RDNA, Vodka Continued, Tequila and Nerr;
- MiniXS, SHADDER, bandaid, Darner and DarlingLucia;
- the VIctory family (VIctory, foxhound, Ocean Drive, VIctory - Bogdy).

### Launchers with a switch of their own

Some launchers load Kerosene only when their own settings say so. The installer changes that one setting, backs the file up first, and the review lists it. Close the launcher before you start: one that's running would write its old settings back.

| Launcher | Where Kerosene goes | What's switched on | Menu key |
| --- | --- | --- | --- |
| Nerr 7 | `runtime\kerosene` | `trainer = kerosene` in `runtime\options.ini` | **F11** |
| SHADDER 12 | `engine\mods`, and `engine\mods-optional`, which its launcher copies from | Its Mod Menu, in `shadder-v12.ini`. This turns worldsmith off. | **F4** |
| DarlingLucia | `Mods` in its data folder | `allowNativeMods` in `launcher-settings.json` | **F9** |

- **DarlingLucia** makes its settings when it first starts. If the last page says there's one more step, start it once, close it, and choose **Repair**.
- **Coming from Nerr 6:** your settings move along to Nerr 7's folder. The older Kerosene and its loader are taken out, because Nerr 7 doesn't start with them there.
- **Darner** loads mods from `%LOCALAPPDATA%\darner\mods`, also when you picked another home folder. A Kerosene beside `darner.exe` runs before that one, so the installer updates both.
- **Nerr 7, DarlingLucia and Tequila** need Kerosene 0.15.0 or newer. That one is built into the installer.

### With the Americas Launcher

The installer finds the emulators the [Americas Launcher](https://github.com/isaac-btw/AmericasLauncher) manages:

- Vodka and Vodka-RDNA: the release, a build from source, or your own copy linked in the launcher;
- Original CNF, LarpCity, LARP-AMD, GIMZZY, LARP-More-Better and MiniXS;
- Darner, ReVIctory, FoxHound, VIctory - SandBar and VIctory - Bogdy;
- custom runners, when they're one of the emulators above.

It reads the launcher's settings, so folders you moved or chose there are found too. If a portable launcher isn't found, choose its folder with **Add a folder…** and all its emulators are added.

- **Vodka built from source** runs from `target\release`. The `vodka.exe` in `target\release\deps` is never started, so Kerosene can't load from there. If you pick `deps`, the installer uses `target\release`.
- **Two Vodkas:** the emulator's page says when the launcher starts Vodka from another folder. Install Kerosene on the one it starts.
- **VIctory - Bogdy** comes with Bogdy Menu, which uses the same keys as Kerosene. The installer asks before turning it off, and uninstalling Kerosene turns it back on. Kerosene's menu opens with **F4** there, or still **F2** if installer 1.0.0 put it in. You can change it in the menu's settings.

This follows the launcher's source code (3.5.4) and is tested on made-up folders. It hasn't been tried in the game yet.

For Nerr 6 and older, turn off its own DLL/ASI loader so plugins don't load twice. For Darner, the installer turns on mods in `darner-settings.txt`, and the review lists that change. Kerosene's [install guides](https://github.com/ACDevkit/Kerosene/tree/main/release) cover special cases.

## Addons and themes

Use **Add addons or themes** to keep your menu, settings, ViceHook and loaders as they are and only add to them. You can also add them during an install.

### From the Workshop

**Browse the Workshop** opens the themes and addons listed on [kerosene.gg/workshop](https://kerosene.gg/workshop/): the releases the Kerosene team has checked and that scanned clean for viruses. The installer only contacts kerosene.gg when you open it.

- **Find what you want:** search by name, author or tag, sort by popularity, newest or name, or show only the staff picks.
- **Each item's page** shows its description and version, what it needs, and whether it suits the copies of Kerosene you picked.
- **Add, update, remove:** cards show what's already installed and what has an update. You can add, update or remove items, and an addon that needs another addon brings it along.
- **Theme packs:** pick which look Kerosene starts in.

They're installed exactly as the menu's Workshop does it:
- **Where they go:** themes in `Kerosene\workshop\themes\<id>`, and an addon's files where its release puts them.
- **The game's own records:** every file goes in `Kerosene\workshop\installed.json`, so **Main Menu > Workshop** sees them as Workshop installs and keeps them up to date.
- **Your settings are kept:** a settings file you changed survives updates and removal.
- **Hand-installed copies:** a copy you put there by hand is replaced only after you approve it, and the Workshop looks after it from then on.

The installer checks everything the way the game does:
- **The list must be signed** (Ed25519) with kerosene.gg's key, the same key built into Kerosene.
- **No replayed lists:** a list older than one already seen is refused.
- **Every file must match:** it's checked against the list's SHA-256 and size.
- **Unsafe items are left out:** an item with an unsafe path or file type never appears.
- **Revoked releases are refused.**
- **Picks are checked again at review:** the installer fetches the list once more and confirms each pick is unchanged and not revoked.
- **No downgrades:** the installer never installs an older version over a newer one.
- **No overlapping files:** one Workshop item never takes over another's files, and a local addon never overwrites a Workshop install.
- **Requirements:** an addon that can't run alongside one already installed is refused. A requirement that's missing or too old is pointed out in the review.
- **Kept in step with the game:** the verified list is also saved in the game's Workshop cache, and `workshop_sequence` moves up with it, so the menu won't accept an older list later.

### Your own files

Under **Your own**, below the Workshop, drop them on the strip, or choose **Add files…** or **Add folder…**. The installer takes:

- **An addon:** a folder or ZIP with one `.asi` at its top (or in its `mods` folder) and its data in its own folder or in `Kerosene\addons\<id>`, as described in [ADDONS.md](https://github.com/ACDevkit/Kerosene/blob/main/docs/ADDONS.md). A single `.asi` works too.
- **A theme:**
  - a theme `.ini`;
  - a theme folder (`theme.ini` with its pictures, fonts and sounds);
  - a ZIP from Theme Studio's **Export as Workshop Theme**.

  Themes go to `mods\Kerosene\themes`, where **Settings > Appearance > Theme** finds them. Tick **Start in this theme** on one, and Kerosene opens in it.

You can also put them in folders named `Addons` and `Themes` beside `Kerosene-Installer.exe` and choose **Find nearby**.

What the installer checks:
- ZIPs are read in memory. Nothing is unpacked until the reviewed changes are written.
- The installer rejects:
  - links and paths that leave the folder;
  - reserved names, such as `ViceHook` or system DLLs;
  - installer scripts;
  - a second copy of Kerosene;
  - anything that isn't an addon's or a theme's file type.
- **Addons:** up to 16 at once, 64 files and 64 MB each.
- **Themes:** 64 files and 8 MB each, the Workshop's limits.

Addons are programs that run inside the game with your Windows account's access. The installer shows each plugin's SHA-256 and asks you to confirm you trust it. It can't tell you whether an addon is safe, and it never runs one.

Addon settings you already have are kept. The installer asks before it replaces a plugin or a theme with a different one. Addons added here aren't Workshop installs: the [Workshop](https://github.com/ACDevkit/Kerosene/blob/main/docs/WORKSHOP.md) can take them over later with **Let the Workshop Manage It**.

## Updates and maintenance

| Choice | What it does |
| --- | --- |
| Workshop items | Installed, updated or removed as Workshop installs: the menu's Workshop sees them and keeps them up to date. |
| Check for Kerosene updates | Sets `update_check` in `mods\Kerosene\settings.ini`. Kerosene tells you in game when there's a new version, and you choose when to install it. |
| The Workshop in the menu | Folded under **Change**. **Turn on the Workshop** sets `workshop_consent` and `workshop_enabled`. **Look for updates when the game starts** sets `workshop_check_start`. **Update themes automatically** sets `workshop_auto_themes`. **Update addons automatically** sets `workshop_auto_addons`, which is off on a new install. Each switch works only when the ones before it are on, and one that can't be used keeps its current value. The installer only writes these together with Kerosene itself. |
| Start in this theme | Sets `theme_file` to the theme, and `holiday_2026=1` so the holiday edition's one-time Christmas start doesn't replace your choice. |
| The latest release | Each time it opens, the installer asks GitHub for the latest ACDevkit/Kerosene release and uses it to install, update and repair. If GitHub doesn't answer within a few seconds, it uses the release built in and says so on the first page. |
| Check for updates, on the first page | Asks GitHub again, for Kerosene and for the installer itself. A release newer than the one built in is downloaded only when you review an install, update or repair. The installer checks it against both the release's checksum list and GitHub's asset digests. |
| Update | For copies older than the release in use. If it can't be downloaded or fails its checks, the installer offers the one built in. |
| Repair | Puts back Kerosene's files that are missing or changed, for copies on the release in use. |
| Check ViceHook, on an emulator's page | Compares its ViceHook with ViceHook's latest release on GitHub. If it's current, the installer says so. If not, it offers to update `ViceHook.dll` and ViceHook's loader, and nothing else: the download is checked against its published checksums, and the old files are backed up. Another program's `xinput1_4.dll` is left alone. Install, update and repair keep a ViceHook that's newer than the one Kerosene comes with. |
| Uninstall | Removes Kerosene's own files. Your settings, saves, addons and themes stay. It works offline. Without a receipt from the installer, it removes only an unmodified official `Kerosene.asi`. |

If the emulators you pick have different update settings, the switch shows a dash and each one keeps its own setting. The installer adds no scheduled task or service, and doesn't sign you up for the Workshop.

## Installation log

Each session writes a log to `%LOCALAPPDATA%\Kerosene\Setup\Logs`. It records what the installer did as short codes with UTC times, and no file names, paths or error messages, so it's safe to paste into a bug report. It stops at 64 KB and is never uploaded. To see it, open **Help**, then **Installation log**, where **Copy log** copies it. (This log comes from Setup 0.1.5.)

The folder is still called `Setup`, the app's name before it became Kerosene Installer, so backups, receipts and logs from earlier versions keep working.

## Backups and recovery

Before the installer replaces or removes a file, it copies it to `%LOCALAPPDATA%\Kerosene\Setup\Backups\<time>`. A `files.txt` there lists every change, with hashes from before and after. Receipts and original loaders are kept beside it, and the upstream `installs.txt` one level up is updated for full installs.

If an antivirus scanner holds a file for a moment, the installer waits a few seconds for it. Every file is checked after it's written. If you cancel, or a write fails, the installer puts back every file it changed. A power cut or a killed process can leave a half-applied change: `files.txt` says which backup belongs where. `files.txt` contains paths that can include your Windows user name, so keep it to yourself.
