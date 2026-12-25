# Developing Kerosene Installer

## What you need

- Windows 10 or 11 (x64) with .NET Framework 4.8. Its own C# 5 compiler builds the app, so there's no SDK to install.
- Node.js 24 and Microsoft Edge, for the artwork and the HTML preview.

```powershell
npm ci
.\Build.ps1 -Test
```

`Build.ps1` downloads the Kerosene release that's built in (once, into `dist\packages`), checks it against pinned hashes, cuts the artwork and compiles the EXE. `-Test` then runs the desktop and preview checks side by side. All of it goes in `dist`, which isn't in the repository.

If the build can't write `Kerosene-Installer.exe`, close the installer you have open from `dist`.

## Where things are

| Path | What |
| --- | --- |
| `src/` | The Windows app: C# 5 and WPF, without XAML files or packages |
| `src/Discovery.cs` | Finds emulators and says what each one is |
| `src/Plan.cs`, `src/Files.cs` | What a task changes, then backups, writing and rollback |
| `src/PlanLaunchers.cs`, `src/Launchers.cs` | What Nerr 7, SHADDER, DarlingLucia and Darner need besides the files, and the edits to their settings |
| `src/Release.cs`, `src/ViceHook.cs`, `src/SelfUpdate.cs` | Releases of Kerosene, ViceHook and the installer itself |
| `src/Workshop.cs`, `src/Items.cs`, `src/Addons.cs` | The Workshop, and your own addons and themes |
| `src/Desktop.cs` | The Start menu and Installed apps entries |
| `src/Window.cs`, `src/Wizard.cs`, `src/WorkshopPages.cs`, `src/Style.cs` | The window, its pages and its look |
| `preview/` | The HTML preview: the same flow on example folders |
| `tests/` | The desktop checks, and a stand-in program for the self-update ones |
| `tools/` | Gets the signed EXE for `Release.ps1` |
| `art/`, `fonts/` | Kerosene's pictures and the brand fonts |

The code's namespace, its lock and its folder (`%LOCALAPPDATA%\Kerosene\Setup`) still use Setup, the app's first name, so backups and receipts from earlier versions keep working.

## The checks

They work on made-up folders and never start an emulator or change your own ones. They cover detection, layouts, consent, conflicts, rollback, uninstall, releases that are newer, damaged or offline, ViceHook, the self-update, the Start menu entries, addons, themes and the Workshop. Every page is rendered to `dist\desktop-*.png`: look at them after changing one.

These use the network or your PC, and are run by hand:

| Command | What it does |
| --- | --- |
| `dist\InstallerTests.exe --launchers nerr lucia` | Only the checks of those launchers: `nerr`, `shadder`, `lucia`, `bogdy`, `forks`, `darner`, `closing`, `themes`, or all without a name |
| `dist\InstallerTests.exe --detect` | Lists the emulators on this PC. Read only. |
| `dist\InstallerTests.exe --release-check` | Fetches and checks the latest Kerosene |
| `dist\InstallerTests.exe --vicehook-check` | Fetches the latest ViceHook and compares each emulator's. Read only. |
| `dist\InstallerTests.exe --installer-check` | Updates a copy in `dist` to the latest published installer |

## The README's pictures

The header shows the app's real pages, from a real install into an example folder. After a change to the first, installing or last page, draw it again:

```powershell
.\Build.ps1 -Test
dist\InstallerTests.exe --pictures
node preview/readme.cjs
```

It writes `header.webp`, `header-still.webp` (for people who turned animations off), the buttons, and `social.png`, the picture for the repository's link previews. `node preview/readme.cjs 0 2 8.5` draws only those seconds, into `dist`.

## Contributing

Bug reports and pull requests are welcome. For a problem with the installer, add its log (**?**, then **Installation log**). For the menu itself, use [Kerosene's issues](https://github.com/ACDevkit/Kerosene/issues). Read [DESIGN.md](DESIGN.md) before changing how the installer looks or what it says.

## The Kerosene release that's built in

Players get new Kerosene releases without a new installer. Update the one built in for offline installs, or when a release has a kind of file the installer doesn't know:

1. Check the new release's ZIPs against its `SHA256SUMS.txt` and GitHub's asset digests.
2. Update the version and both hashes in `Build.ps1` and `src/Release.cs`, and the version in `preview/app.js`.
3. Use its published ZIPs as they are. The signing side refuses an installer with an unsigned program in it, except the `Kerosene.asi` of a published release. `SDL3.dll` is allowed by its hash, so a new version of it has to be added on the signing side first.
4. Run `.\Build.ps1 -Test`. "Verified embedded release packages" fails if there's a file the installer doesn't know.

## Releasing

The version is `SetupVersion` in `src/Window.cs`, and nowhere else. Installed copies offer a release to their users as soon as it's published, so publishing comes last.

1. Set `SetupVersion`, and add the version to the top of [CHANGELOG.md](../CHANGELOG.md).
2. Run `.\Build.ps1 -Test`, commit and push to `main`.
3. Run `.\Release.ps1`. It asks for the signed EXE, waits for it, and makes a draft release with its checksums and notes. It takes about 5 minutes and needs `gh` signed in as ACDevkit.
4. Look at the draft on GitHub, then choose **Publish release**.
5. Run `dist\InstallerTests.exe --installer-check`. It updates a test copy from the release, as a player's installer would.

If `Release.ps1` stops, run it again: it replaces its own draft, and never a published release.

The signed EXE is built and signed on GitHub from the commit on `main`, after the same checks as `Build.ps1 -Test`. It isn't the one in your `dist`. Don't change it afterwards, because any edit breaks the signature. What it carries is checked too: see the section above.

What the self-update relies on, so don't change it without a plan for the copies already out there:

- the tag is `v` and three numbers, such as `v1.0.1`, and the release isn't marked as a pre-release;
- the assets are `Kerosene-Installer.exe` and `Kerosene-Installer-<version>-SHA256SUMS.txt`;
- a signed copy only accepts an update with the same publisher name in its signature. If the certificate's name changes, those copies send people to the download page instead.
