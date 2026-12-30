# Developing Kerosene Installer

## What you need

- Windows 10 or 11 (x64) with .NET Framework 4.8. Its own C# 5 compiler builds the app, so there's no SDK to install.
- Node.js 24 and Microsoft Edge, for the icon, the page checks and the pictures.

```powershell
npm ci
.\Build.ps1 -Test
```

`Build.ps1` downloads the Kerosene release that's built in and Microsoft's WebView2 package (once, into `dist\packages`), checks them against pinned hashes, makes the icon and compiles the EXE. `-Test` then runs the checks side by side, in about a minute. All of it goes in `dist`, which isn't in the repository.

If the build can't write `Kerosene-Installer.exe`, close the app you have open from `dist`, or build into another folder: `.\Build.ps1 -Folder dist\new`.

## Where things are

It's one EXE: a window that shows the page in `ui/` with WebView2, on the code in `src/`. The page can't touch the PC. It asks, from a fixed list, and C# checks every request again.

| Path | What | Its checks |
| --- | --- | --- |
| `ui/` | The page: `pages.js` draws it, `app.js` answers to it, `flame.js` is the fire. `sample.js` stands in for the PC in a browser and isn't in the EXE | `tests/ui/check.cjs` |
| `src/Window.cs`, `src/Bridge.cs` | The start, the window, and everything the page can ask for | `tests/app/BridgeTests.cs` |
| `src/Discovery.cs`, `src/Homes.cs` | Finds the emulators Kerosene goes into, and says what each one is. `Homes.cs` has those with a folder in AppData, and the ones Kerosene doesn't know by name | `tests/Tests.cs`, `tests/Homes.cs` |
| `src/Seek.cs`, `src/Builds.cs` | Searches every drive, and knows each emulator and how it starts, as [BUILDS.md](BUILDS.md) lists | `tests/app/BuildTests.cs` |
| `src/Plan.cs`, `src/Files.cs` | What a task changes, then backups, writing and rollback | `tests/Tests.cs` |
| `src/PlanLaunchers.cs`, `src/Launchers.cs` | What Nerr 7, SHADDER, DarlingLucia, Darner and Coroq need besides the files, and the edits to their settings | `tests/Launchers.cs` |
| `src/Play.cs` | Starts the game and watches it. Never closes it | `tests/app/PlayTests.cs` |
| `src/Saves.cs`, `src/Backups.cs` | Game progress, and Kerosene's own files | `tests/app/SavesTests.cs`, `tests/app/BackupTests.cs` |
| `src/Workshop.cs`, `src/Items.cs`, `src/Addons.cs` | The Workshop, and what an addon or theme may hold | `tests/Tests.cs` |
| `src/Own.cs`, `src/Removing.cs`, `src/Shop.cs` | Your own files, taking mods out, and what the Workshop brings along | `tests/app/OwnTests.cs`, `tests/app/RemovingTests.cs`, `tests/app/ShopTests.cs` |
| `src/GameMods.cs`, `src/Vicerpf.cs` | Mods for the game's own files, and vicerpf, which builds them in. It runs as a program of its own and answers in JSON | `tests/app/GameModTests.cs`, with `tests/VicerpfStub.cs` in its place |
| `src/Switches.cs` | Addons on and off, the theme it starts in, its menu's settings | `tests/app/SwitchTests.cs`, `tests/app/OptionTests.cs` |
| `src/Release.cs`, `src/News.cs`, `src/ViceHook.cs` | Releases of Kerosene and what's new in them, and ViceHook | `tests/Tests.cs` |
| `src/SelfUpdate.cs`, `src/Desktop.cs` | The app's own update, the Start menu and Installed apps | `tests/app/AppTests.cs`, `tests/Tests.cs` |
| `tools/` | Makes the icon and the pictures in `docs/`, builds in another Kerosene, and gets the signed EXE for `Release.ps1` | |
| `art/`, `fonts/` | Kerosene's logo and icon, and the brand fonts | |

The code's namespace, its lock and its folder (`%LOCALAPPDATA%\Kerosene\Setup`) still use Setup, the app's first name, so backups and receipts from earlier versions keep working. WebView2's files and the choices in Settings are in `%LOCALAPPDATA%\Kerosene\Installer`.

## The checks

```powershell
.\Build.ps1 -Test
node tests/ui/check.cjs
node tests/ui/gallery.cjs --check
```

The first does real installs on made-up PCs in throwaway folders. It never starts an emulator or changes your own ones. The second goes through every page in a hidden browser, by mouse, keyboard and a made-up controller, and saves pictures of them in `dist\ui`: look at them after changing one. The third is about the gallery below. GitHub runs all three for every pull request and every push to `main`.

These run only a part, or use the network or your PC:

| Command | What it does |
| --- | --- |
| `dist\AppTests.exe Shopping Launching` | Only the tests with those names, from `tests/app` |
| `dist\EngineTests.exe --launchers nerr lucia` | Only the checks of those launchers: `nerr`, `shadder`, `lucia`, `bogdy`, `forks`, `darner`, `closing`, `themes`, `coroq`, `homes`, `more`, or all without a name |
| `dist\EngineTests.exe --detect` | Lists the emulators on this PC. Read only. |
| `dist\EngineTests.exe --release-check` | Finds the latest Kerosene |
| `dist\EngineTests.exe --vicehook-check` | Fetches the latest ViceHook and compares each emulator's. Read only. |
| `dist\EngineTests.exe --app-check` | Updates a copy in `dist` to the latest published version of the app |

## Game mods and vicerpf

[vicerpf](https://github.com/0x000NULL/vicerpf) builds a mod into copies of the game's archives, and its mod loader gives those to the game. Nothing of it is in the EXE or in this repository. The app downloads the newest release, keeps it in `%LOCALAPPDATA%\Kerosene\Setup\vicerpf\<version>` and runs `vicerpf.exe` as a program of its own.

- `src/GameMods.cs` has what the page can ask for, the review and the commit. The mod loader goes in as a normal `Batch`, and vicerpf does the rest.
- `src/Vicerpf.cs` has the download, the commands and what their answers mean. Nothing else in the app knows how vicerpf talks.
- `src/GameFolder.cs` keeps the game's folder that a player chose, for an emulator that doesn't say it. It's in `vicerpf\game-folders.txt`, a line for each mods folder.
- In `ui/`, look for `gamemods`, `gameadd` and `MODS.game`. [DESIGN.md](DESIGN.md#game-mods) says why it looks the way it does, and [GAME-MODS.md](GAME-MODS.md) has each message with what to do.

### How it's called

| In the app | Command |
| --- | --- |
| The Mods page, and before and after each change | `vicerpf mod list --mods <mods folder> --json --game <game folder>` |
| The review of a new mod | `vicerpf mod check --mods <mods folder> --json -- <game folder> <mod>` |
| Add | `vicerpf mod install --mods <mods folder> --json -- <game folder> <mod>`, with `--force` before the `--` when it's for another version of the game and the player agreed |
| Remove, Switch off, Switch on | `vicerpf mod uninstall`, `off` or `on`, `--mods <mods folder> --json -- <game folder> <name>` |
| Rebuild them, Clean up | `vicerpf mod redeploy --mods <mods folder> --json -- <game folder>` |

- **Answers** are JSON on standard output, one object a line. A line with `progress` says which archive it's at, with `percent`, `part` and `parts`. Warnings are lines on standard error that start with `warning: `.
- **Exit code** 0 is done, 1 is an `error` in vicerpf's words, and 3 is a file that another program has open. `Plain` takes out of those words what only helps at a command line.
- **It never asks.** Its input is closed, so it can't wait for an answer.
- **Cancel** ends the process. vicerpf undoes a change that was stopped halfway at the start of its next command, so the app runs `mod list` right away and compares the mods folder with how it was. Only when that isn't sure does the player hear that it isn't. A review ends the same way when its page is left, with `leavereview`, and a list that takes two minutes is given up.

### Testing it

`Build.ps1 -Test` also builds `tests/VicerpfStub.cs`, which answers in vicerpf's place with the same words, exit codes and JSON, on a made-up mods folder. The tests need neither the game nor the network:

```powershell
dist\AppTests.exe Rebuilding FetchingVicerpf
```

A test tells it how to answer with the name of the mod, or with a word in `says.txt`: it can fail, stop halfway or find a file in use. The page's side is in `tests/ui/check.cjs` and in the gallery's states that start with `game-`, `review-game` and `say-game`.

What the stub can't tell you is whether the real vicerpf still answers that way. After changing `src/Vicerpf.cs`, try it with the real one and a copy of a mods folder: add a mod, switch it off and on, remove it, and cancel one halfway.

### A newer vicerpf

There's nothing to do for one. Players get the newest release when they add a mod, switch one on or rebuild, and the app has no version to update. If it starts to use something that's new in vicerpf, raise `Least` in `src/Vicerpf.cs` to the version that has it. An older copy on a player's PC then counts as none, and the app gets the newer one.

What the app relies on in vicerpf's releases, so look here first if a new one doesn't work:

- the tags are `v` and three numbers, in `0x000NULL/vicerpf` and in `0x000NULL/vicerpf-modloader`;
- `vicerpf-v<version>-windows-x64.zip` has a folder of that name with `vicerpf.exe`, `LICENSE` and `THIRD_PARTY_NOTICES.md`, and `SHA256SUMS` is beside it;
- the mod loader is `vicerpf_mods.dll`, with `vicerpf_mods.dll.sha256`;
- the commands, JSON names and exit codes above;
- the words of five lines that have no JSON yet: a change that isn't finished, mods built for another version of the game, a mod made for another version, an old archive that's still open, and those about the mod loader. If vicerpf changes one of them, the app can say the wrong thing or refuse a mod. Look for `Regex`, `StartsWith` and `Contains` in `src/Vicerpf.cs`.

### Another emulator

It has to load `.dll` files from its mods folder. If its settings don't say where the game is, the player is asked. Try the mod loader in the game first. Then add its name to `GameBuilds` in `src/GameMods.cs`, and to `Works` in `src/Vicerpf.cs`, where a build that only loads mods from some version on can be checked too. The names are also in the message in `GameMods.cs`, in `ui/app.js`, and in the [guide](GUIDE.md#game-mods).

## The gallery

Every part of the interface in each of its states (normal, pointed at, pressed, keyboard, off), and over 150 states of its screens, on one page. It's made from the app's own files on sample data, so it can't drift from the app. None of it goes into the EXE.

```powershell
node tests/ui/gallery.cjs
```

It makes `dist/gallery/index.html` and opens it. Run it again after changing `ui`. Press a screen to use it at full size, and pick another window or text size at the top. With `--check` it goes through every state, checks that the right words are there and that nothing is cut off, and saves a picture of each in `dist/gallery/pictures`.

A new state is one line in `tests/ui/gallery/states.js`: its name, the sample data, how to get there, and words that have to be on it.

## The pictures

The animations and the guide's pictures show the real app, on its sample data, in a hidden browser. Time stands still between two frames, so they come out the same however fast your PC is. After changing how a page looks, draw them again:

```powershell
node tools/readme.cjs
node tools/release.cjs
```

| Script | Makes, in `docs/` |
| --- | --- |
| `tools/readme.cjs` | `header.webp`, `header-still.webp` (for people who turned animations off), `social.png` (the repository's link preview), the guide's pages, game mods step by step, and the buttons |
| `tools/release.cjs` | `release.webp` and `release-still.webp`, on top of the release |

Both use `tools/film.cjs`. To look at a few moments first, name the seconds: `node tools/readme.cjs 0.9 4.5` puts them in `dist\film`. `node tools/readme.cjs pages` makes only the guide's. There's never a picture of the game in them.

## Contributing

Bug reports and pull requests are welcome. For a problem with the app, add its log (**Settings**, then **Log**). For the menu itself, use [Kerosene's issues](https://github.com/ACDevkit/Kerosene/issues). Read [DESIGN.md](DESIGN.md) before changing how the app looks or what it says.

## The Kerosene release that's built in

Players get new Kerosene releases without a new version of the app. Update the one built in for offline installs, or when a release has a kind of file the app doesn't know. After the Kerosene release is published:

1. Run `tools\bundle_kerosene.ps1`. It downloads the release's ZIPs, checks them against its `SHA256SUMS.txt` and GitHub's own hashes, and writes the version and both hashes into `src/Release.cs`, and the release's notes into `src/News.md`.
2. Run the checks. "Verified embedded release packages" fails if there's a file the app doesn't know.

*What's new* in the app is read from the notes of the newest release on GitHub, each time the app checks for updates, so there is nothing to write for it. Without a connection it's `src/News.md`. `src/News.cs` reads them, and wants what every release has had since 0.14.0:

- `## Highlights`, with a `### Name` for each, its place in the menu in *italics* under it, and lines that start with `- **What it is**`. The first three go on Home, so put the best ones first.
- `## Also new`, with lines like `- **Name** (*Place > In the menu*): what it does`.

Emojis, links, names and issue numbers are fine. A small update can have only `## Fixed` and `## Changed`, with the same kinds of lines. Without any of those sections, Home links to the release instead.

Use the published ZIPs as they are. The signing side refuses an EXE with an unsigned program in it, except the `Kerosene.asi` of a published release. `SDL3.dll` and WebView2's two files are allowed by their hashes, so a new version of one has to be added on the signing side first.

## Releasing

The version is `SetupVersion` in `src/Window.cs`, and in `src/app.manifest`. Installed copies offer a release to their users as soon as it's published, so publishing comes last.

1. Set the version, and add it to the top of [CHANGELOG.md](../CHANGELOG.md). If a new Kerosene comes out with it, publish that first and build it in, as above.
2. Run the checks, commit and push to `main`. Wait until GitHub's own checks of that commit are green.
3. Run `.\Release.ps1`. (`.\Release.ps1 -Preview` only writes the notes to `dist\notes.md`, to read them first.) It asks for the signed EXE, waits for it, and makes a draft release with its checksums, the notes from the changelog, the Kerosene that's built in and a picture: `docs/release.webp` for the version it was made for, and the README's `docs/header.webp` for others. It stops if `src/News.md` is about another Kerosene than the one built in. It takes about 5 minutes and needs `gh` signed in as ACDevkit. Nobody can see a draft yet.
4. Try the signed EXE in `dist\signed`, and look at the draft on GitHub. Then choose **Publish release**, not as a pre-release.
5. Run `dist\EngineTests.exe --app-check`. It updates a test copy from the release, as a player's app would.

If `Release.ps1` stops, run it again: it replaces its own draft, and never a published release.

The signed EXE is built and signed on GitHub from the commit on `main`, after the same checks as `Build.ps1 -Test`. It isn't the one in your `dist`. Don't change it afterwards, because any edit breaks the signature. What it carries is checked too: see the section above.

What the self-update relies on, so don't change it without a plan for the copies already out there:

- the tag is `v` and three numbers, such as `v1.0.1`, and the release isn't marked as a pre-release;
- the assets are `Kerosene-Installer.exe` and `Kerosene-Installer-<version>-SHA256SUMS.txt`;
- a signed copy only accepts an update with the same publisher name in its signature. If the certificate's name changes, those copies send people to the download page instead.
