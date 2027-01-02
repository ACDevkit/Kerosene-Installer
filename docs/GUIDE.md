# Using Kerosene Installer

Kerosene Installer installs [Kerosene](https://github.com/ACDevkit/Kerosene) and ViceHook for GTA VI offline story mode, keeps them up to date, adds mods, backs up your saves and starts your game.

![Home: the version of Kerosene, whether it's up to date, and your emulators](preview.webp)

**On this page:** [Get it](#get-it) · [Your emulators](#your-emulators) · [Install and update](#install-and-update) · [Play](#play) · [Mods](#mods) · [Saves](#saves) · [Settings](#settings) · [Keyboard and controller](#keyboard-and-controller) · [The app itself](#the-app-itself) · [If something goes wrong](#if-something-goes-wrong)

## Get it

Download `Kerosene-Installer.exe` from [the latest release](https://github.com/ACDevkit/Kerosene-Installer/releases/latest) and open it. That one file is the whole app, and it runs from any folder.

- **It needs** Windows 10 or 11 (x64), .NET Framework 4.8, which Windows already includes, and Microsoft Edge WebView2, which most PCs have. If WebView2 is missing, the app says so and links to it.
- **No administrator rights.** It runs as your own Windows user.
- **On Linux,** use `install.sh` from the [Kerosene release](https://github.com/ACDevkit/Kerosene/releases/latest).

**Check your download.** The EXE is signed: right-click it and choose **Properties > Digital Signatures**. Windows can still show a warning while a release is new. Each release also has a file of SHA-256 checksums, to compare with:

```powershell
Get-FileHash .\Kerosene-Installer.exe
```

**What it connects to.** GitHub, for the latest Kerosene, ViceHook and Kerosene Installer. kerosene.gg, when you open Mods. GitHub again for [vicerpf](https://github.com/0x000NULL/vicerpf), only for game mods: when you press Get vicerpf, and when you add one, switch one on or rebuild them. It sends nothing about you or your PC beyond the request itself, and has no telemetry. Links, such as Discord or Ko-fi, open in your browser, and only when you press them.

## Your emulators

![Emulators: each one found, its version of Kerosene and what you can do](guide-emulators.webp)

The app searches every drive when it opens, wherever you keep your emulators and whatever their folders are called. It only looks at names, and reads the few files that tell it which emulator it found. It knows [about 60](BUILDS.md).

- **Yours is missing?** Press **Add a folder** and pick the folder you start the game from. You can paste a path in that window. A portable Americas Launcher adds all its emulators.
- **Options** opens an emulator's own page, with everything you can do with it: mods, Kerosene's settings, repair, its launcher and folders, and uninstall. Below that are its folders, versions, menu key and how long you played.
- **From Home or Play,** press the sliders on an emulator's tile, or press the tile you've already chosen again.
- **Many emulators?** With more than 8 there's a search on top. The ones with an update come first.
- **Make this my emulator** picks the one that Play, Mods and the bar at the bottom are about. Pressing its tile does the same.

![An emulator's options: mods, settings, repair, folders and uninstall](guide-options.webp)

Kerosene goes into all of these, with their native and their classic engine:

- LARP and its variants, VODKA, VODKA-RDNA, Vodka Continued, Tequila and Nerr
- MiniXS, SHADDER, SHADDER Native, Bandaid, Darner and DarlingLucia
- Coroq, Suspect, Leila, Clancy, Mandy, VCRR, Kestrel Next and ReVIve
- EngineHook and CNF 2.0
- the VIctory family: VIctory, Foxhound, Ocean Drive, VIctory - Bogdy

Most other forks of LARP, VODKA and VIctory can have it too. The review says when Kerosene hasn't been tried with one, and the message at the start of the game names the menu's key. An emulator that Kerosene can't go into can still be started from the app.

### Launchers with a switch of their own

Some launchers load Kerosene only when their own settings say so. The app changes that one setting, backs the file up first, and lists it in the review. Close the launcher before you start: one that's running would write its old settings back.

| Launcher | Where Kerosene goes | What's switched on | Menu key |
| --- | --- | --- | --- |
| Nerr 7 | `runtime\kerosene` | `trainer = kerosene` in `runtime\options.ini` | **F11** |
| SHADDER 12 | `engine\mods`, and `engine\mods-optional`, which its launcher copies from | Its Mod Menu, in `shadder-v12.ini`. This turns worldsmith off. | **F4** |
| DarlingLucia | `Mods` in its data folder | `allowNativeMods` in `launcher-settings.json` | **F9** |
| SHADDER Native | the same two folders, for both of its engines | The same, in `shadder-native.ini` | **F4** |
| Darner | `%LOCALAPPDATA%\darner\mods` | Mods, in `darner-settings.txt` | **F6** |
| Coroq | `%LOCALAPPDATA%\Coroq\kerosene` | ViceHook, as a script hook in `%APPDATA%\Coroq\settings` | **F7** |

- **DarlingLucia and Coroq** make their settings when they first start. If the result says there's one more step, start it once, close it, and choose **Repair Kerosene**.
- **Coming from Nerr 6:** your settings move along to Nerr 7. The older Kerosene and its loader are taken out, because Nerr 7 doesn't start with them there. On Nerr 6 and older, turn off its own DLL/ASI loader so plugins don't load twice.
- **Darner:** a Kerosene beside `darner.exe` runs before the one in its mods folder, so both are updated. One in a folder that Darner no longer loads from is moved over.
- **VIctory - Bogdy** comes with Bogdy Menu, which uses the same keys. The app asks before turning it off, and uninstalling Kerosene turns it back on. The menu key is **F4** there, or still **F2** if installer 1.0.0 put it in.
- **A Kerosene beside the launcher** of Clancy, Mandy, VCRR, Kestrel Next or ReVIve runs before the one in AppData, so the app looks after that one and updates both. The same goes for one in Leila's `engines` folder.
- **Suspect and Clancy** use **F6** with their native engine and **F4** with the other. The app shows the key of the one you've chosen there.
- **Coroq, Suspect, Leila, Clancy, Mandy, VCRR, Kestrel Next and ReVIve** need Kerosene 0.15.5 or newer.
- **EngineHook and CNF 2.0** need Kerosene 0.15.7 or newer, which comes with the app.
- **EngineHook** keeps all mods off after a game that crashed or was force-closed, Kerosene too. Turn them on again on its Mods page.
- **Kestrel Next** 0.40 and newer start a native version that keeps all mods off. For Kerosene, start the game with `start-kestrel-classic.cmd` in its folder. That version has saves of its own.
- **Coroq's portable mode:** with a folder called `portable` beside `Coroq.exe`, both paths in the table are in there.

### With the Americas Launcher

The app reads the settings of the [Americas Launcher](https://github.com/isaac-btw/AmericasLauncher), so the emulators it manages are found too, also in folders you chose there.

- **Two of the same:** the emulator's page says when the launcher starts it from another folder. Put Kerosene in the one it starts.
- **Vodka built from source** runs from `target\release`. If you pick the `deps` folder in it, the app uses the right one.

## Install and update

The big button at the bottom is always the next step: **Install Kerosene**, **Update Kerosene**, or **Play** when nothing needs doing.

1. Close the game and your emulator.
2. Press **Install Kerosene**, or **Install** beside an emulator.
3. Look over the review: where it goes, which mods come along, whether Kerosene looks for updates and uses the Workshop, and every file that changes.
4. If there's something to agree to, it's right above the big button. The first time, that's the licences. Tick it and press **Install**.

A review is about the emulator you started from. **More emulators** does the same for more of them at once.

The last page shows the menu key. On a controller, press **RB** and **D-pad left** together (PlayStation: **R1** and **Left**).

| Choice | What it does |
| --- | --- |
| **Update** | Puts in the newer version. Your settings, saves, addons and themes stay. **Update all** does every emulator at once. |
| **Repair** | Puts back Kerosene's own files that are missing or were changed. |
| **Install … over it** | For a copy that doesn't say its version. If you made or got a custom build, keep a copy of it first. |
| **Check ViceHook** | Compares ViceHook with its latest release and offers to replace only that. A newer or custom one is never replaced without asking. |
| **Uninstall** | Removes Kerosene's own files. Your settings, saves, addons and themes stay. It works for every copy, also one you put in by hand or changed, and backs it up first. |

- **Always the latest.** The app asks GitHub for the newest Kerosene when it opens, and checks the download against the release's checksums and GitHub's own. Without a connection, it uses the version built in.
- **Nothing is half done.** Every file is checked after it's written. If you cancel or something fails, every file is put back.
- **The app never closes your game.** If it's open, it asks you to close it.

## Play

![Play: your emulator, its menu key and the big Play button](guide-play.webp)

**Play** does what your emulator's own shortcut or launcher does, so its settings count. The bar then shows how long you've been playing.

- **Open launcher** is there instead for emulators that can't be started from outside, such as SHADDER, MiniXS, DarlingLucia, Clancy and Mandy. Press Play in the launcher that opens. Kerosene works in these as in any other.
- **Choose launcher** means that no launcher was found. Pick the program you start the game with, once.
- **LARP** can run as Xbox Series X or Series S. That choice is on its page under Emulators.
- **After it starts,** the app minimises. You can change that in Settings.

[BUILDS.md](BUILDS.md) lists how each one is started. Not every one has been tried with the real game yet, so please report one that doesn't start.

The app never offers, links to or helps you find the game's files.

## Mods

![Mods: the Workshop's addons and themes](guide-mods.webp)

Addons add to Kerosene's menu, and themes change how it looks. Pick mods in any of the three tabs, press **Review**, and add them all at once. Drop files on the window at any time to add your own.

### Installed

- **Switch an addon on or off.** Its files stay. It's the same list that Kerosene's own menu uses.
- **Start in it** picks the theme Kerosene opens with. A theme with several looks asks which one.
- **Update** one mod or all of them. A mod that was taken off the Workshop says so, with the reason.
- **Remove** one with the bin beside it, or select several. What an addon saved stays, unless you tick the box.

Close the game first. While you play, change these in Kerosene's menu.

### Workshop

The addons and themes from [kerosene.gg/workshop](https://kerosene.gg/workshop/). Search by name, author or tag, sort them, or show only the staff picks. **Add** on a card picks it, and pressing the card opens its page. That page says what it needs and whether it fits your version of Kerosene. An addon that needs another brings it along.

They're installed as the menu's own Workshop does it, so the game sees them and can keep them up to date. The app checks everything the way the game does:

- the list is signed with kerosene.gg's key (Ed25519), and one older than you've already seen is refused;
- every file matches the list's SHA-256 and size;
- revoked releases, unsafe paths and file types, downgrades, and items that would overwrite each other are refused;
- your picks are checked once more in the review.

### Your own files

Choose files or a folder, or drop them on the window:

- **An addon:** an `.asi`, or a folder or ZIP with one `.asi` at its top or in its `mods` folder, and its data, as in [ADDONS.md](https://github.com/ACDevkit/Kerosene/blob/main/docs/ADDONS.md). Up to 16 at once, with 64 files and 64 MB each.
- **A theme:** an `.ini`, a theme folder, or a ZIP from Theme Studio's **Export as Workshop Theme**. Up to 16 at once, with 64 files and 8 MB each.

Folders named `Addons` and `Themes` beside the app get a button of their own.

Every file is checked before it's listed, and that checked copy is what's installed. Links, paths that leave the folder, system DLLs, a second Kerosene and other file types are refused, and the app says why.

**Addons are programs** that run inside the game with your Windows account's access. The app shows each one's SHA-256 and asks whether you trust it. It can't tell you if an addon is safe, and it never runs one.

### Game mods

These change the game itself, like its textures, sounds or map. They're ZIPs or folders with a `vicerpf-mod.json` in them, and they're listed under **Installed**. The section shows on LarpCity, VODKA, VIctory, VIctory-NVIDIA, Foxhound and Ocean Drive, and on a LARP that's new enough to load mods. The mod loader has run in the game on LarpCity, VODKA and VIctory-NVIDIA so far, so please report it if one doesn't load on the others.

- **Add one** by dropping it on the window, or with **Add a game mod**. They go in one at a time, each with its own review. [Adding game mods](GAME-MODS.md) goes through it step by step.
- **vicerpf does the work.** It's a separate free program. The app asks before it downloads it from GitHub the first time. After that, adding a mod, switching one on and rebuilding get the newest one first, and the review says so. Each download is checked against the release's checksums. It's kept in `%LOCALAPPDATA%\Kerosene\Setup\vicerpf`.
- **The game's own files never change.** vicerpf builds changed copies of the game's archives in the emulator's mods folder, and its mod loader, `vicerpf_mods.dll`, gives them to the game. Some archives are many gigabytes, so this can take a few minutes and needs the space.
- **It needs to know where your game is.** The app reads that from the emulator's own settings. If it isn't set there, choose the folder on this page.
- **Switch one off, or remove it.** Removing the last one takes the mod loader out too, unless you have files of your own for it in the `rpf` or `loose` folder.
- **Rebuild them** after the game was updated. The page says when that's needed. If an old archive was open when its mod went, **Clean up** there deletes it.

**Saves > Kerosene backups** doesn't cover game mods, because their archives are too big to copy each time. If adding one fails or you cancel, vicerpf puts back what it changed, and the app tells you if it can't. If it was done already, the app says so. To go back to an older version of a mod, add its ZIP again.

## Saves

![Saves: backups of your game progress](guide-saves.webp)

### Game progress

Your progress is backed up each time the game starts, and the last 10 are kept. **Back up now** makes one of your own, which stays until you delete it.

**Restore** puts an earlier one back. What you have now is backed up first, so you can go back again. Close the game before you do. The newest few are shown, and **Show all** opens the rest.

### Kerosene backups

Before the app replaces or removes a file, it copies it. **Restore** puts an emulator back to how it was before that update, repair or change to its mods. You see what changes first. Settings you changed since then stay.

They're in `%LOCALAPPDATA%\Kerosene\Setup\Backups`, and **Open the folder** takes you there. Each has a `files.txt` that lists what changed. It can include your Windows user name, so keep it to yourself.

## Settings

![Settings for the app and its look](guide-settings.webp)

There are three tabs: **This app**, **Kerosene's menu**, and **Help and about** with the guide, the log, the Start menu and the licences.

| Setting | What it does |
| --- | --- |
| **Start on** | Home or Play. |
| **When the game starts** | Minimise, stay open or close. Time isn't counted while the app is closed. |
| **Look for updates** | When the app opens, or only when you ask. |
| **Update Kerosene** | Ask first, or update as soon as it's out. If there's something to agree to, it waits for you. |
| **Text size** | 100 to 200%. |
| **Background** | Wild, Calm, Still or Off. It stays still if animations are off in Windows. |
| **Background follows the mouse** | On or off. |
| **Ko-fi card** | Shown or hidden. Kerosene is free either way. |

**Kerosene's menu** has the switches for one emulator: update checks, the Workshop, and whether the Workshop updates your themes and addons by itself. They're the same settings as in the game.

## Keyboard and controller

| | Keyboard | Controller (Xbox names) |
| --- | --- | --- |
| Move | Arrow keys or Tab | D-pad or left stick |
| Press | Enter or Space | **A** |
| Back or cancel | Esc | **B** |
| The big button | Tab to it, then Enter | **Y** |
| Search everything | Ctrl K | **X** |
| Previous or next page | | **LB**, **RB** |

The app shows the right names for PlayStation and Nintendo controllers too. It works with screen readers and Windows' contrast themes.

## The app itself

**In your Start menu.** The first time you open it, the app asks to add itself to Windows. If you said no in 1.5.0, it asks once more. You can also do it later in **Settings > Help and about**. It's copied to `%LOCALAPPDATA%\Programs\Kerosene Installer` for your account only, and you can delete the download afterwards. Windows Search finds it, and you uninstall it in **Settings > Apps > Installed apps**. Kerosene and your backups stay when you do.

**Updates.** When a newer version is out, Home says so. Nothing is downloaded until you choose **Update the app**. The download is checked against the release's SHA-256 and GitHub's own. If your copy is signed, the new one has to be from the same publisher. The old version is kept until the new one runs, and goes back if it doesn't.

**Coming from 1.5.0.** Update from inside it, or open the new download. Close 1.5.0 first. The new version takes the old one's place in your Start menu and in Installed apps, so you only have one. If you open an old download later, it doesn't undo that. Your emulators, mods, settings and backups stay.

## If something goes wrong

- **Kerosene doesn't open in the game:** use **Repair Kerosene** on the emulator's page, then check the menu key there. Kerosene's [install guides](https://github.com/ACDevkit/Kerosene/tree/main/release) cover special cases.
- **A file is in use:** close the game and the emulator's launcher, and try again. The app waits a few seconds for antivirus scanners by itself.
- **The power went out while it was writing:** use **Repair Kerosene**, or restore the last one under **Saves > Kerosene backups**.
- **A game mod doesn't show in the game:** look under **Mods > Installed** first. It says when the mod loader is gone, when the game was updated, and when two mods change the same file. [Adding game mods](GAME-MODS.md#when-it-says-something) has every message and what to do.
- **Report a problem:** open **Settings > Help and about > Log** and press **Copy the log**, then [open an issue](https://github.com/ACDevkit/Kerosene-Installer/issues). The log has only short codes and times, no names, folders or messages. It's never uploaded, and older ones are in `%LOCALAPPDATA%\Kerosene\Setup\Logs`.

The folder is still called `Setup`, the app's first name, so backups and logs from earlier versions keep working.
