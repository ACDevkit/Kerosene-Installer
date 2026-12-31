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
| `tools/readme.cjs` | `header.webp`, `header-still.webp` (for people who turned animations off), `social.png` (the repository's link preview), the guide's pages and the buttons |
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
