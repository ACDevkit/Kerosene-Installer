0.15.7-alpha 2027-01-01
**Extra protection for your mods folder, EngineHook and CNF 2.0 support, and fixes for Noclip, Auto Drive, Body Shape and Full Upgrade.** Six contributors have work in it.

## ✨ Highlights

### 🛡️ Block Known Bad Files
*Settings > Advanced, on by default*

- **Extra protection for your mods folder**: files known to be bad are kept out, at the start and while you play. The Workshop checks its downloads the same way
- **Nothing is deleted.** Blocked Files shows what was moved and why
- **Nothing about you or your files is sent.** Kerosene gets a signed list from kerosene.gg every 3 hours, also with the Workshop off, and compares it on your PC. You can switch it off
- It isn't a virus scanner: it knows only files that are on the list, and one that was there before you started the game may have run once

### 🚀 EngineHook and CNF 2.0
- **Kerosene runs on both now**, with the menu and hotkeys
- **EngineHook**: either zip, menu on **F4**
- **CNF 2.0** (`cnf.exe`, [#685](https://github.com/ACDevkit/Kerosene/issues/685)): the larp zip, menu on **F7**. Each CNF build is a new folder, so install again after a new one

## 🛠️ Fixed
- **Noclip stops when you let go**, and no longer keeps going up by itself
- **Noclip, Freecam and Spooner Mode go where you look.** By [A6uh](https://github.com/A6uh) ([#658](https://github.com/ACDevkit/Kerosene/pull/658))
- **Auto Drive no longer crawls after it brakes hard** ([#686](https://github.com/ACDevkit/Kerosene/issues/686), [#572](https://github.com/ACDevkit/Kerosene/issues/572))
- **Full Upgrade picks only tire grips made for your vehicle** ([#665](https://github.com/ACDevkit/Kerosene/issues/665)). Found by [3150214587](https://github.com/3150214587) ([#666](https://github.com/ACDevkit/Kerosene/pull/666)). If your car still slides, choose the upgrade or Stock again in Mod Shop Anywhere
- **Body Shape keeps working after a plugin reload.** Found by [RageMC](https://github.com/RageMC) ([#180](https://github.com/ACDevkit/Kerosene/pull/180)) and [Infiexe](https://github.com/Infiexe) ([#457](https://github.com/ACDevkit/Kerosene/pull/457))
- **Pause Mission Timers works with VISE.** By [krsy](https://github.com/krsy) ([#663](https://github.com/ACDevkit/Kerosene/pull/663), [#661](https://github.com/ACDevkit/Kerosene/issues/661))
- **Smaller ones**: the new folders of ReVIve, vcrr, Coroq and Tequila, saved outfits, Reveal Map, cleaner plugin reloads (by [maqrashi](https://github.com/maqrashi), [#491](https://github.com/ACDevkit/Kerosene/pull/491)) and the log with VISE (by [3150214587](https://github.com/3150214587), [#681](https://github.com/ACDevkit/Kerosene/pull/681))

## 🔄 Changed
- **ViceHook 0.40.1** in both zips (was 0.38.1): it [supports EngineHook and CNF 2.0](https://github.com/0x000NULL/vicehook/releases/tag/v0.40.1)
- **Add All to Wardrobe reminds you to save first**: some story missions can't go on when you own every piece of clothing ([#667](https://github.com/ACDevkit/Kerosene/issues/667), [#655](https://github.com/ACDevkit/Kerosene/issues/655))
- **[SECURITY.md](https://github.com/ACDevkit/Kerosene/blob/main/SECURITY.md)**: how to check your download, and how to report a problem privately

**Good to know:**
- **CNF 2.0:** ViceHook makes no copies of your saves there, so keep one yourself.
- **EngineHook** keeps mods off after a crash. Turn them on again on its Mods page.
- **Auto Drive** can still drive up close to the car ahead ([#686](https://github.com/ACDevkit/Kerosene/issues/686)).

## Download
> **✨ [Kerosene Installer](https://github.com/ACDevkit/Kerosene-Installer/releases/latest)** (Windows). One app that finds your emulator, installs Kerosene and keeps it up to date. EngineHook and CNF 2.0 need version 2.0.2 or newer. The zips below work with all of them.

| Your launcher | Download |
|---|---|
| CNF 2.0, larp (the older CNF), GIMZZY's build, LarpCity, larp-amd, larp-more-better, Nerr, Vodka, Vodka Continued, Tequila, vodka-rdna, MiniXS, bandaid, SHADDER (Native too) | `Kerosene-0.15.7-alpha-larp.zip` |
| VIctory, foxhound, Ocean Drive, darner | `Kerosene-0.15.7-alpha-victory-darner.zip` |
| EngineHook, DarlingLucia, VIctory Bogdy, Coroq, Suspect, Leila, clancy-larp, Mandy, vcrr, Kestrel Next, ReVIve | either one |

The menu opens with **F4** on most launchers, **F6** on darner and Suspect Native, **F7** on CNF 2.0, VIctory, foxhound, Ocean Drive and Coroq, **F11** on Nerr 7, **F9** on DarlingLucia, **F3** on Leila and **F2** on Mandy.

- **Updating:** close the game and double-click **`update.bat`** in your `Kerosene` folder. Your settings, looks, outfits and saved vehicles are kept.
- **New install:** extract the zip and double-click **`install.bat`**.
- **Linux (Wine, Proton, Steam Deck):** the same zips. Run **`bash install.sh`**, and later **`bash update.sh`**.

`Kerosene-0.15.7-alpha-SHA256SUMS.txt` has both zips' SHA-256, and `update.bat` checks every download against it.

---

Thank you to **[A6uh](https://github.com/A6uh)**, **[krsy](https://github.com/krsy)**, **[3150214587](https://github.com/3150214587)**, **[RageMC](https://github.com/RageMC)**, **[Infiexe](https://github.com/Infiexe)** and **[maqrashi](https://github.com/maqrashi)** for their pull requests, and to everyone who sent a report ([docs/CREDITS.md](https://github.com/ACDevkit/Kerosene/blob/main/docs/CREDITS.md)). Every change, with the details: [CHANGELOG.md](https://github.com/ACDevkit/Kerosene/blob/main/CHANGELOG.md).

🌐 **Website:** [kerosene.gg](https://kerosene.gg) · 💬 **Discord:** [discord.gg/sDN7XhsYy7](https://discord.gg/sDN7XhsYy7) · 🪶 **Fluxer:** [fluxer.gg/FzUNNmdM](https://fluxer.gg/FzUNNmdM)

<sub>Kerosene is free. If you enjoy it, a tip on [Ko-fi](https://ko-fi.com/kerosenemenu) helps keep it maintained.</sub>

