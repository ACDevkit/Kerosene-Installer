# How each build is recognised and started

`src/Builds.cs` holds this as code. Checked on 29 December 2026 by reading each build's source, start files, release lists and README, and by searching the text of the copies on one PC. Checked again on 1 January 2027 for what Kerosene supports. **Play was tried with the real game, VODKA among them, by 29 December 2026, but not with every build here.** Builds change weekly, so check a build again before relying on its row.

## Rules

- A build is known by its own files, never by the name or place of a folder. Players unpack, install, rename and move them freely.
- Play does what the build's own shortcut, launcher or start file does, so the player's settings count. The game's program is never started directly.
- No such way? The button opens the build's launcher. It never opens a folder in place of one.
- No launcher found? The player is asked for it once, and the app remembers.
- Kerosene goes wherever its own installer puts it, and where [the rule for other builds](#builds-kerosene-doesnt-know-by-name) fits. The rest can still be started.
- A program that only has the right name isn't enough: a second file, or a text inside it, has to match.
- Fakes exist for many of these. Never download or run one to find something out.

## Play

| Build | Known by | What Play runs | Kerosene |
| --- | --- | --- | --- |
| VODKA, Vodka Biscuit, VODKA Legacy | `vodka-launcher.exe` that has `create_desktop_shortcut` in it | `vodka-launcher.exe --play` | Yes |
| VODKA-RDNA from 1.5.0-pre.1 | the same | the same | Yes |
| Vodka Continued | `vodka-continued-launcher.exe` | `--play`. Its native version, the default since 1.1.4, runs the game as `native\<ID>\larp.exe` in `%APPDATA%\app.skuza.vodka\cache`, or in `cacheDir` of its `launcher-config.json` | Yes |
| LARP, LarpCity, LARP-AMD, larp-frontier | `bin\larp.exe` and `series-x.cmd` | the script `series-x.cmd` names, with `-SeriesS` for Series S | Yes |
| Bandaid | `Bandaid.exe` and `bin\larp.exe` | the same script | Yes |
| GIMZZY | `COPYRIGHT-GIMZZY.txt` | `bin\menu.ps1 -Quick`, in its own window. `GimzzyLarp.exe --play` writes over the player's choices. Version 6 has no menu there: `Gimzzy Launcher.exe --quick` | Yes |
| LARP-More-Better | `larp-launcher.exe` that has `--play` in it | `larp-launcher.exe --play` | Yes |
| Nerr, Nerr 7 | `Nerr Launcher.exe` or `Nerr.exe`, and `runtime\bin` | `--play` | Yes |
| Foxhound, Ocean Drive | `Foxhound.exe` or `OceanDrive.exe`, and `victory.exe` | `--play`. Ocean Drive has `OceanDrive-AMD.exe` too, for a PC with an AMD card and none from NVIDIA | Yes |
| VIctory - Bogdy | `VIctory-Bogdy-Launcher.exe` | `--play`. It says why it failed in `mobile-play.log` | Yes |
| Darner | `darner*.exe` with `DARNER_GAME_DIR` in it | the program itself, beside the game or with that setting | Yes, unless `%LOCALAPPDATA%\darner` is a link |
| VIctory SandBar, VIctory-NVIDIA | `scripts\play-nvidia.ps1`; `victory.exe` with `victory-settings.txt` in it | `Play-VIctory.cmd -NoStartScreen`; the program itself | Yes |
| Suspect | `Suspect-Launcher*.exe`, whatever a browser added to the name | `--play` | Yes |
| Leila | `leila*.exe` that has `dev.tshado.leila` in it | `--play` | Yes |
| Tequila from 0.8.1 | `tequila-launcher.exe` that has `--play` in it | `tequila-launcher.exe --play` | Yes |
| Coroq | `coroq-desktop.exe` | `--play "<the game>"`, from the library in its settings | Yes |
| VCRR | `vcrr-launcher.exe` | `bin\launch.ps1`, which starts the classic version | Yes |
| ReVIve | `revive.exe` and `revive-runtime.exe` | `--play` | Yes |
| Kestrel Next | `start-kestrel-next.cmd` | that file. From 0.40 on it starts the native version, which keeps mods off; `start-kestrel-classic.cmd` starts the other, with saves of its own | Yes |
| EngineHook | `enginehook.exe` | `enginehook.exe play`, as its own Play button does, with its choices for the intro and full screen from `data\settings\enginehook-settings.txt`. The launcher is the same program without `play`, so only a start with `play` counts as the game | Yes, from 0.15.7 |
| CNF 2.0 | `bin\cnf.exe`, without a `series-x.cmd` | `launch.cmd`. It asks for the game the first time and keeps it in `%LOCALAPPDATA%\cnf\game.txt` | Yes, from 0.15.7 |
| FUNK | `funk-launcher.exe` | `--play` | As LARP |
| sixmoon | `bin\sixmoon.exe` | `play "<the game>"`, with the program for the graphics card. Skips its cloud saves and automatic save backup | By the rule |
| LarpRTX | `larp-rtx-launcher.exe` | `--play` | By the rule |
| Kelvaroq | `kelvaroq-desktop.exe` | `--play "<the game>"`, from the library in its settings | No, it only starts its own kind of plugin |
| JAXE | `jaxe.ps1` that has `$NoGui` in it | `jaxe.ps1 -NoGui` | No, it removes other mods |
| Palmline | `launcher-edition.txt` that starts with "palmline" | `Palmline-Launcher.exe -Start` | By the rule |
| LarpSandwich Native | `LarpSandwich.exe` and `START.cmd` | `START.cmd` | By the rule |
| Hustler | `PLAY.cmd` and `bin\shadermaker.exe` | `PLAY.cmd` | By the rule |
| Anachronic, LimberDev | their launchers | `--play` | By the rule |
| JustCity, EMU-XBOX | `JustCity.exe`; `GameSetup.exe` and `launch.exe` | that file, JustCity with `play` | By the rule |
| HITMAN V7, VIctory Hydra, VIctory-LITE | `Play-V7.cmd`; `Warm-Shaders.cmd`; `Play-4GB-VRAM.cmd` | `Play-V7.cmd` with its launcher's choices; `Play-VIctory.cmd`; `Play-4GB-VRAM.cmd` | By the rule |
| Whiplash, RAZDA4A-XEN | `whiplash.ini`; `RAZDA4A XEN.bat` | `play-series-x.cmd` or `-s`; the `.bat` with `--no-gui` | By the rule |

## Open launcher

These have no way to start the game from outside: SHADDER, MiniXS, DarlingLucia, Clancy, Mandy, VODKA-RDNA up to 1.4.2 (Kerosene supports these), and Project Kovak, Yotikz, Vesper, Hyperport, Battlemage Unified, LarpSandwich, Beer, Old Wolf, ReVIctory, ReVictory-RDNA3, VIvidia, Thanos Larp, Whiplash's launcher, longroad (its options only count from its launcher), kuma and the first JAXE.

A build in XSEmu's `runners` folder opens XSEmu, which gives it its settings.

## Where Kerosene goes

As its own installer does it, from Kerosene 0.15.5 on. `src/Homes.cs` holds the second table and the rule after it.

| Build | Folder | Menu key |
| --- | --- | --- |
| LARP and its kind, GIMZZY, Bandaid | `mods`, and ViceHook's loader in `bin` | F4 |
| VODKA, VODKA-RDNA, Vodka Continued, Tequila | `mods` beside the program, and the loader. Both of Tequila's and Vodka Continued's engines use those | F4 |
| LARP-More-Better | `mods`, no loader | F4 |
| Nerr 7; older Nerr | `runtime\kerosene`; `runtime\mods` | F11; F5 |
| SHADDER 12, SHADDER Native | `engine\mods` and `engine\mods-optional`. Its Mod Menu is in `shadder-v12.ini`, or `shadder-native.ini` for both of Native's engines | F4 |
| MiniXS | `%LOCALAPPDATA%\larp\mods` | F4 |
| EngineHook | `mods` beside the program, no loader. Nothing starts from `data\mods`: that's for changed game files | F4 |
| CNF 2.0 | `mods`, and the loader in `bin` | F7 |
| VIctory, Foxhound, Ocean Drive | `%LOCALAPPDATA%\victory\mods` | F7 |
| VIctory - Bogdy | `mods` of the version that's chosen, one up from its `native` folder | F4 |
| Darner | `%LOCALAPPDATA%\darner\mods` | F6 |
| DarlingLucia | `Mods` in its data folder | F9 |

These load one folder in AppData, wherever their program is, and need no loader:

| Build | Folder in `%LOCALAPPDATA%` | Menu key |
| --- | --- | --- |
| Coroq | `Coroq\kerosene`, listed under `scriptHooks` in `%APPDATA%\Coroq\settings`. Portable: `portable\Local` and `portable\Roaming` beside `Coroq.exe` take their place | F7 |
| Suspect | `Suspect\mods`, or in the folder its `home.txt` or `SUSPECT_HOME` names | F4, or F6 with Suspect Native |
| Leila | `Leila\mods` | F3 |
| Clancy | `clancy\mods` | F4, or F6 with its native engine |
| Mandy | `leonida\mods` | F2 |
| VCRR | `vcrr\mods`, only when its own folder isn't known. Else `mods` in that, the only one its native version reads | F4 |
| Kestrel Next | `kestrel-next\mods` | F4 |
| ReVIve | `ReVIve\mods`; `VictoryX\mods` up to 30 December 2026 | F4 |

The last five load mods beside their program before those, and Leila the ones in `engines`. A Kerosene that's there already is the one that runs, so the app looks after that one, and updates the one in AppData along with it.

### Builds Kerosene doesn't know by name

The game's program of every fork of LARP, VODKA and VIctory names both `xgameruntime` and `xinput1_4.dll`. When a build's does, Kerosene goes in `mods` (one folder up when the program is in `bin`) with ViceHook's loader beside the program, as Kerosene's own installer does for a folder it's shown. The app says that it hasn't been tried there. It's only for a build it recognised or a folder the player picked: any other program is never offered on its own. JAXE is left out because it removes other mods.

## Left out

- For Linux only: SlaktarnVI, PengVIn, xmem, larc-linux. (Windows downloads of PengVIn are fakes.)
- Nothing of their own to know them by: plain VIctory, kilo-nvidia.
- No files any more, or never a release: Arbor-mix, NVIctory, Whiskey, DexNom.

## Names that mislead

- `victory.exe`, `Play-VIctory.cmd` and `larp-launcher.exe` are in several builds. Battlemage Unified has LARP-More-Better's file names, but no `--play`.
- `LarpSandwich.exe` is two programs. `START.cmd` tells them apart.
- HITMAN V7's game runs as `GTAVI.exe`, SHADDER Native's as `engine\native\tequila.exe`, and Vodka Continued's native one as `larp.exe`.
- Clancy's native game is `bin\native\clancy-game.exe`. `suspect-native-maker.exe` prepares Suspect's, and isn't the game.
- `%LOCALAPPDATA%\larp\mods` and `%LOCALAPPDATA%\victory\mods` are each shared by several builds.
- Anachronic and Vodka Continued use VODKA's settings folder.
