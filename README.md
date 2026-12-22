# Kerosene Installer

Installs [Kerosene](https://github.com/ACDevkit/Kerosene), the free story-mode menu for GTA VI, with ViceHook, and keeps it up to date. One EXE for Windows, no administrator rights, open source.

![Kerosene Installer's first page: the emulators found on this PC and what to do next](docs/preview.png)

**[Download](https://github.com/ACDevkit/Kerosene-Installer/releases/latest)** · [Guide](docs/GUIDE.md) · [kerosene.gg](https://kerosene.gg) · [Discord](https://discord.gg/sDN7XhsYy7) · [Fluxer](https://fluxer.gg/FzUNNmdM)

## What it does

- **Finds your emulators**, including the ones the Americas Launcher manages, and shows where each one stands.
- **Installs, updates, repairs and uninstalls Kerosene.** It looks up the latest release each time it opens, and has one built in for installing offline.
- **Checks ViceHook** and updates it on its own when there's a newer one.
- **Adds addons and themes** from the [Workshop](https://kerosene.gg/workshop/) or your own files.
- **Backs up every file it replaces**, and puts everything back if something fails.
- **Updates itself** when you say so: an icon appears beside **?** when a newer version is out.

## Use it

1. Download `Kerosene-Installer.exe` and open it. It needs Windows 10 or 11 (x64), and works from any folder.
2. Close the game, then choose **Install** beside your emulator.
3. Start the game as usual. The last page shows the key that opens the menu.

It can also stay on your PC as a normal app, in the Start menu and Windows Search. The [guide](docs/GUIDE.md) covers everything else. On Linux, use `install.sh` from the [Kerosene release](https://github.com/ACDevkit/Kerosene/releases/latest).

## Check your download

Each release has a `SHA256SUMS.txt`. In PowerShell, compare it with:

```powershell
Get-FileHash .\Kerosene-Installer.exe
```

## What it connects to

- **GitHub**, for the latest Kerosene, ViceHook and Kerosene Installer releases.
- **kerosene.gg**, only when you open the Workshop.

It sends nothing about you or your PC beyond the request itself, and has no telemetry. Its log stays on your PC and has no names or paths in it.

## Build it

```powershell
npm ci
.\Build.ps1 -Test
```

The EXE lands in `dist`. See [DEVELOPING.md](docs/DEVELOPING.md) for what you need, how the code is laid out and what the checks cover.

## Contributing

Bug reports and pull requests are welcome. For a problem with the installer, open an [issue here](https://github.com/ACDevkit/Kerosene-Installer/issues) with its log (**?**, then **Installation log**). For the menu itself, use [Kerosene's issues](https://github.com/ACDevkit/Kerosene/issues). Read [DESIGN.md](docs/DESIGN.md) before changing how the installer looks or what it says.

## Credits and licence

The installer was originally written by [mokkamokacaffe](https://github.com/mokkamokacaffe). It's under the [MIT licence](LICENSE), like Kerosene. What it includes from others is listed in [licenses](licenses/README.md).
