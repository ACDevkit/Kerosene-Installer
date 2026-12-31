0.15.6-alpha 2026-12-31
**A small update with fixes: Mod Shop Anywhere opens on Tequila 1.0 and no longer drops your FPS, the weather you pick stays, and training locks no longer wear out your health and stamina.** Four contributors have work in it.

## 🛠️ Fixed

### 🔧 Mod Shop Anywhere
- **It opens on Tequila 1.0**, and on other launchers where it said "doesn't work here". By [vulcan-raven](https://github.com/vulcan-raven) ([#646](https://github.com/ACDevkit/Kerosene/pull/646)), reported by [jonaaa20](https://github.com/jonaaa20) ([#638](https://github.com/ACDevkit/Kerosene/issues/638))
- **No more "Kerosene was just reloaded" at every try**, in all five Anywhere menus. It came from a second copy of Kerosene in the game. Reported by [tw1st31337](https://github.com/tw1st31337) on Coroq ([#637](https://github.com/ACDevkit/Kerosene/issues/637))
- **No more drop to 3 to 10 FPS while it opens.** It loads at your frame rate now, in about 2 seconds, and says "Opening the mod shop..." at once. Barber, Nails, Tattoo and Clothes Anywhere load that way too

### 🌦️ Weather
- **The weather you pick no longer changes back by itself** on launchers with a weather fix of their own: Coroq, Vodka, Vodka Continued, Tequila, LARP More Better, SHADDER and Nerr. **Keep This Weather** puts a changed one back at once. Reported by [IAmZT90](https://github.com/IAmZT90), with a log and a video ([#644](https://github.com/ACDevkit/Kerosene/issues/644))

### 💪 Training locks
- **They no longer wear out your health and stamina**, down to blurred sight and staggering. Found by [RadicalInquisitor](https://github.com/RadicalInquisitor) ([#617](https://github.com/ACDevkit/Kerosene/issues/617))

### And
- **Make It My Personal Vehicle** no longer makes the car disappear when the game is slow to follow it. By [fraustiz](https://github.com/fraustiz) ([#419](https://github.com/ACDevkit/Kerosene/pull/419)), with a French translation
- **KERO Radio** should no longer crash the game with VISE. From [Ruslik31](https://github.com/Ruslik31)'s [#616](https://github.com/ACDevkit/Kerosene/pull/616), for [#614](https://github.com/ACDevkit/Kerosene/issues/614) (not tried with VISE yet)
- **Searches** find every Turkish İ, I, ı and i, and accented capitals. By [3150214587](https://github.com/3150214587) ([#610](https://github.com/ACDevkit/Kerosene/pull/610)), reported by [bugycugy](https://github.com/bugycugy) ([#542](https://github.com/ACDevkit/Kerosene/issues/542))
- **No more false virus alarm** over `install.bat`. Some of its variable names set it off, so they have other names now, and it works as before. VirusTotal found nothing in `install.bat` or `update.bat` (0 of 62, December 30)

## 🔄 Changed
- **ViceHook 0.38.1** in both zips (was 0.38.0), with [one crash fix](https://github.com/0x000NULL/vicehook/releases/tag/v0.38.1): the game could close when you loaded a save after a failed spawn

**Good to know:**
- **A save that already lost health or stamina to a training lock** isn't repaired by itself ([#617](https://github.com/ACDevkit/Kerosene/issues/617)).
- **Tire Sidewall** is still missing in Every Part in the Game, the other half of [#638](https://github.com/ACDevkit/Kerosene/issues/638).
- **A mission can still change the weather you picked.** Switch **Keep This Weather** on to keep yours.
- **With VISE**, a radio station you switch off stays on the wheel, silent, until you restart the game.
- **New to the Anywhere menus or Make It My Personal Vehicle?** They're still experimental (EXP): save your game first.

## Download
> **✨ [Kerosene Installer](https://github.com/ACDevkit/Kerosene-Installer/releases/latest)** (Windows). One app that finds your emulator, installs Kerosene and keeps it up to date. LARP More Better 0.9 and the launchers that came with 0.15.5 need version 2.0.0 or newer. The zips below work with all of them.

| Your launcher | Download |
|---|---|
| larp (CNF), GIMZZY's build, LarpCity, larp-amd, larp-more-better, Nerr, Vodka, Vodka Continued, Tequila, vodka-rdna, MiniXS, bandaid, SHADDER (Native too) | `Kerosene-0.15.6-alpha-larp.zip` |
| VIctory, foxhound, Ocean Drive, darner | `Kerosene-0.15.6-alpha-victory-darner.zip` |
| DarlingLucia, VIctory Bogdy, Coroq, Suspect, Leila, clancy-larp, Mandy, vcrr, Kestrel Next, ReVIve | either one |

The menu opens with **F4** on most launchers, **F6** on darner and Suspect Native, **F7** on VIctory, foxhound, Ocean Drive and Coroq, **F11** on Nerr 7, **F9** on DarlingLucia, **F3** on Leila and **F2** on Mandy.

- **Updating:** close the game and double-click **`update.bat`** in your `Kerosene` folder. Your settings, looks, outfits and saved vehicles are kept.
- **New install:** extract the zip and double-click **`install.bat`**.
- **Linux (Wine, Proton, Steam Deck):** the same zips. Run **`bash install.sh`**, and later **`bash update.sh`**.

`Kerosene-0.15.6-alpha-SHA256SUMS.txt` has both zips' SHA-256, and `update.bat` checks every download against it.

---

Thank you to **[vulcan-raven](https://github.com/vulcan-raven)**, **[Ruslik31](https://github.com/Ruslik31)**, **[3150214587](https://github.com/3150214587)** and **[fraustiz](https://github.com/fraustiz)** for their pull requests, and to **[IAmZT90](https://github.com/IAmZT90)**, **[kellne](https://github.com/kellne)**, **[jonaaa20](https://github.com/jonaaa20)**, **[tw1st31337](https://github.com/tw1st31337)**, **[RadicalInquisitor](https://github.com/RadicalInquisitor)** and **[bugycugy](https://github.com/bugycugy)** for their reports ([docs/CREDITS.md](https://github.com/ACDevkit/Kerosene/blob/main/docs/CREDITS.md)). Every change, with the details: [CHANGELOG.md](https://github.com/ACDevkit/Kerosene/blob/main/CHANGELOG.md).

🌐 **Website:** [kerosene.gg](https://kerosene.gg) · 💬 **Discord:** [discord.gg/sDN7XhsYy7](https://discord.gg/sDN7XhsYy7) · 🪶 **Fluxer:** [fluxer.gg/FzUNNmdM](https://fluxer.gg/FzUNNmdM)

<sub>Kerosene is free. If you enjoy it, a tip on [Ko-fi](https://ko-fi.com/kerosenemenu) helps keep it maintained.</sub>

