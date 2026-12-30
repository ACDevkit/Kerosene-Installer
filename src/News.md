0.15.5-alpha 2026-12-30
**The game's own barber, tattoo parlour, clothes shop and mod shop right where you stand, a personal vehicle of your choice, guns that stay after a save, and nine more launchers.** Work from twenty-seven pull requests by seventeen contributors is in this one.

## ✨ Highlights

### 💈 The game's own shops, anywhere (EXP)
*Player > Wardrobe > Anywhere, and Vehicle > Mod Shop Anywhere*

- **Barber, Nails, Tattoo, Clothes and Mod Shop Anywhere**: the game's real shop menus where you stand, free of charge, as Jason or Lucia (Nails: Lucia only). By [D-E-N-U](https://github.com/D-E-N-U) ([#446](https://github.com/ACDevkit/Kerosene/pull/446))
- **Tattoos come off again**: Remove in Tattoo Anywhere, and Wardrobe > Remove Tattoos. They stay yours, and any tattoo you own goes back on, also after Add All marked them all as worn ([#471](https://github.com/ACDevkit/Kerosene/issues/471))
- **Anywhere Options**: room for 30,000 pieces of clothing instead of 5,700, and what only passers-by wear. Off at first

### 🚗 Make It My Personal Vehicle (EXP)
*Vehicle*

- **The car, truck or motorcycle you're driving becomes Jason's or Lucia's own**, registered by the game itself. By [fraustiz](https://github.com/fraustiz) ([#419](https://github.com/ACDevkit/Kerosene/pull/419)), asked for in [#279](https://github.com/ACDevkit/Kerosene/issues/279), [#450](https://github.com/ACDevkit/Kerosene/issues/450) and [#582](https://github.com/ACDevkit/Kerosene/issues/582)

### 🔫 Your guns stay yours
- **Guns Kerosene gives you are still there after a save**, with their parts. [esurfing-BYG](https://github.com/esurfing-BYG) found the way and tried it in game ([#432](https://github.com/ACDevkit/Kerosene/issues/432))
- **Customize Weapons knows the gun you hold.** By [DineshSolanki](https://github.com/DineshSolanki) ([#575](https://github.com/ACDevkit/Kerosene/pull/575))

### 🎭 Missions in someone else's look
- **Your look stays on in missions, and no longer keeps their checkpoints from being made**, a likely cause of the emptied inventory ([#454](https://github.com/ACDevkit/Kerosene/issues/454))
- **Revert to Yourself** brings back tattoos, make-up, nails and skin detail too, and hair no longer flickers while you move

### 🚀 Nine more launchers
- **Coroq** ([#475](https://github.com/ACDevkit/Kerosene/issues/475)), **Suspect** (Native and Classic), **Leila** and **SHADDER Native**: played, and they work
- **clancy-larp** ([#568](https://github.com/ACDevkit/Kerosene/issues/568), [#588](https://github.com/ACDevkit/Kerosene/issues/588)), **Mandy**, **vcrr**, **Kestrel Next** and **ReVIve**: new, and not played yet. Tell us how it goes
- **Vodka Continued** and **Tequila** work in their normal and native versions, and **LARP More Better 0.9** installs and updates again ([#570](https://github.com/ACDevkit/Kerosene/issues/570))
- A launcher we don't know by name? Give `install.bat` from the larp zip its folder: it checks whether Kerosene can load there

## 🆕 Also new
- **Pause Mission Timers** (EXP, *Mission*). By [maqrashi](https://github.com/maqrashi) ([#536](https://github.com/ACDevkit/Kerosene/pull/536)), asked for in [#466](https://github.com/ACDevkit/Kerosene/issues/466) and [#387](https://github.com/ACDevkit/Kerosene/issues/387)
- **Match PC Clock, Faster Clock and Random Weather** (EXP, *World > Time & Weather*). By [maqrashi](https://github.com/maqrashi) ([#523](https://github.com/ACDevkit/Kerosene/pull/523)), asked for in [#569](https://github.com/ACDevkit/Kerosene/issues/569)
- **Add All for one kind of clothing**, with Yes and Stop. It stops before the game's room is full. By [maqrashi](https://github.com/maqrashi) ([#495](https://github.com/ACDevkit/Kerosene/pull/495)), asked for in [#250](https://github.com/ACDevkit/Kerosene/issues/250)
- **Show Startup Notification** (*Settings > Appearance*): switch the ready message off. By [timorjay](https://github.com/timorjay) ([#577](https://github.com/ACDevkit/Kerosene/pull/577)), asked for in [#573](https://github.com/ACDevkit/Kerosene/issues/573)
- **Translations**: Chinese by [ReSerendipity](https://github.com/ReSerendipity) ([#561](https://github.com/ACDevkit/Kerosene/pull/561)) and [juzi730](https://github.com/juzi730) ([#602](https://github.com/ACDevkit/Kerosene/pull/602)), Korean by [reikys](https://github.com/reikys) ([#540](https://github.com/ACDevkit/Kerosene/pull/540)), Turkish by [bugycugy](https://github.com/bugycugy) ([#541](https://github.com/ACDevkit/Kerosene/pull/541)). What 0.15.5 adds still shows in English

## 🛠️ Fixed
- **Auto Drive** slows down for bends, brakes for people and goes round stopped cars on Fast and Aggressive. With the work of [chendaleiQ](https://github.com/chendaleiQ) ([#181](https://github.com/ACDevkit/Kerosene/pull/181)), [akarakalp](https://github.com/akarakalp) ([#420](https://github.com/ACDevkit/Kerosene/pull/420)) and [D-E-N-U](https://github.com/D-E-N-U) ([#229](https://github.com/ACDevkit/Kerosene/pull/229)), for [#351](https://github.com/ACDevkit/Kerosene/issues/351) and [#572](https://github.com/ACDevkit/Kerosene/issues/572)
- **Outfits** remember a hood up, a cap backwards, tucked in and rolled up ([#546](https://github.com/ACDevkit/Kerosene/issues/546); save Jason's and Lucia's outfits once more), and nothing of the last outfit stays on
- **Body Shape and Stand Straight When Taller** stay after a load. From [akarakalp](https://github.com/akarakalp)'s [#421](https://github.com/ACDevkit/Kerosene/pull/421), for [#415](https://github.com/ACDevkit/Kerosene/issues/415) and [#452](https://github.com/ACDevkit/Kerosene/issues/452)
- **Children always keep their clothes.** By [maqrashi](https://github.com/maqrashi) ([#494](https://github.com/ACDevkit/Kerosene/pull/494))
- **Saved Vehicles come back with every part** ([#490](https://github.com/ACDevkit/Kerosene/pull/490)), and **sets of tires and Pro Builds go on and come off whole** ([#488](https://github.com/ACDevkit/Kerosene/pull/488)). Both by [maqrashi](https://github.com/maqrashi)
- **Wheels no longer scrape the road or lose their tires** after a change in the Mod Shop ([#363](https://github.com/ACDevkit/Kerosene/issues/363), [#146](https://github.com/ACDevkit/Kerosene/issues/146))
- **The crash after about a thousand pieces of clothing**, the one on a 65th piece on one person, and Put Clothes Back leaving pieces off. From [Infiexe](https://github.com/Infiexe)'s [#551](https://github.com/ACDevkit/Kerosene/pull/551)
- **The freeze with VI Emotes** about 10 seconds after the start ([#564](https://github.com/ACDevkit/Kerosene/issues/564); not confirmed with VI Emotes yet)
- **Possible crashes** with Drivetrain & Sound ([#486](https://github.com/ACDevkit/Kerosene/pull/486)) and vehicles that can't hold parts ([#492](https://github.com/ACDevkit/Kerosene/pull/492)), both by [maqrashi](https://github.com/maqrashi), and with Saved Character Looks, by [sadlynotbased](https://github.com/sadlynotbased) ([#444](https://github.com/ACDevkit/Kerosene/pull/444))
- **The menu's arrow keys no longer open the phone** in native versions. From [UnexpectedRobot](https://github.com/UnexpectedRobot)'s [#558](https://github.com/ACDevkit/Kerosene/pull/558), for [#574](https://github.com/ACDevkit/Kerosene/issues/574), [#576](https://github.com/ACDevkit/Kerosene/issues/576) and [#624](https://github.com/ACDevkit/Kerosene/issues/624)
- **B and pad combos stay out of the game**, in native versions too. By [A6uh](https://github.com/A6uh) ([#533](https://github.com/ACDevkit/Kerosene/pull/533), [#548](https://github.com/ACDevkit/Kerosene/pull/548)), for [#566](https://github.com/ACDevkit/Kerosene/issues/566)
- **Suspect's own keys stay Suspect's**, and Spooner Mode's Delete no longer sets off a hotkey. From [molotovah](https://github.com/molotovah)'s [#625](https://github.com/ACDevkit/Kerosene/pull/625)
- **Cash & Bank** keeps working next to WardrobeStudio. The cause was found by [Paradox101](https://github.com/Paradox101) ([#579](https://github.com/ACDevkit/Kerosene/pull/579))
- **LARP More Better 0.9 stopping at the start**: `install.bat` takes out an old loader that can cause it ([#594](https://github.com/ACDevkit/Kerosene/issues/594); not confirmed yet)

## 🔄 Changed
- **ViceHook 0.38.0** in both zips (was 0.33.0), and less work each frame. That may help with the stutters some of you saw ([#549](https://github.com/ACDevkit/Kerosene/issues/549), [#585](https://github.com/ACDevkit/Kerosene/issues/585), [#438](https://github.com/ACDevkit/Kerosene/issues/438); not confirmed yet)
- **The description box** under the menu fits its text
- **One pad button as a hotkey** now tells you what you lose in the game and asks once more
- **`update.bat`** looks again with the newest installer before it says it can't find Kerosene

**Good to know:**
- **Save your game before you try the Anywhere menus or Make It My Personal Vehicle.** Both are new and use the game's own shop and garage scripts. Don't save from the pause menu while Tattoo Anywhere is open.
- **Keep Anywhere Options on once you use them**: a game started without them, or without Kerosene, drops the extra clothes.
- **Clothes Anywhere gives for good**: what you put on there stays yours.
- **Copied Kerosene into LARP More Better 0.9 by hand?** Run `install.bat` from the new zip once. After that, `update.bat` works.
- **Vodka Continued**: its native version needs 1.1.4 or newer for mods.
- **EXP** marks what's still experimental. What was checked in game and what wasn't yet is in the [changelog](https://github.com/ACDevkit/Kerosene/blob/main/CHANGELOG.md).
- A saved police car can still come back in the wrong colour ([#412](https://github.com/ACDevkit/Kerosene/issues/412)).

## Download
> **✨ [Kerosene Installer](https://github.com/ACDevkit/Kerosene-Installer/releases/latest)** (Windows). One app that finds your emulator, installs Kerosene and keeps it up to date. LARP More Better 0.9 and the launchers new in 0.15.5 need version 2.0.0 or newer. The zips below work with all of them.

| Your launcher | Download |
|---|---|
| larp (CNF), GIMZZY's build, LarpCity, larp-amd, larp-more-better, Nerr, Vodka, Vodka Continued, Tequila, vodka-rdna, MiniXS, bandaid, SHADDER (Native too) | `Kerosene-0.15.5-alpha-larp.zip` |
| VIctory, foxhound, Ocean Drive, darner | `Kerosene-0.15.5-alpha-victory-darner.zip` |
| DarlingLucia, VIctory Bogdy, Coroq, Suspect, Leila, clancy-larp, Mandy, vcrr, Kestrel Next, ReVIve | either one |

The menu opens with **F7** on Coroq, **F6** on Suspect Native, **F4** on Suspect Classic, SHADDER Native and most others, **F3** on Leila and **F2** on Mandy.

- **Updating:** close the game and double-click **`update.bat`** in your `Kerosene` folder. Your settings, looks, outfits and saved vehicles are kept.
- **New install:** extract the zip and double-click **`install.bat`**.
- **Linux (Wine, Proton, Steam Deck):** the same zips. Run **`bash install.sh`**, and later **`bash update.sh`**.

`Kerosene-0.15.5-alpha-SHA256SUMS.txt` has both zips' SHA-256, and `update.bat` checks every download against it.

---

Thank you to **[D-E-N-U](https://github.com/D-E-N-U)**, **[maqrashi](https://github.com/maqrashi)**, **[A6uh](https://github.com/A6uh)**, **[akarakalp](https://github.com/akarakalp)**, **[fraustiz](https://github.com/fraustiz)**, **[Infiexe](https://github.com/Infiexe)**, **[chendaleiQ](https://github.com/chendaleiQ)**, **[DineshSolanki](https://github.com/DineshSolanki)**, **[Paradox101](https://github.com/Paradox101)**, **[timorjay](https://github.com/timorjay)**, **[sadlynotbased](https://github.com/sadlynotbased)**, **[UnexpectedRobot](https://github.com/UnexpectedRobot)**, **[molotovah](https://github.com/molotovah)**, **[ReSerendipity](https://github.com/ReSerendipity)**, **[juzi730](https://github.com/juzi730)**, **[reikys](https://github.com/reikys)** and **[bugycugy](https://github.com/bugycugy)** for their pull requests, to **[DarthPotato](https://github.com/DarthPotato)**, **[mokkamokacaffe](https://github.com/mokkamokacaffe)** and **BIGWORM** for testing, and to everyone whose reports and logs found the bugs fixed here ([docs/CREDITS.md](https://github.com/ACDevkit/Kerosene/blob/main/docs/CREDITS.md)). Every change, with the details: [CHANGELOG.md](https://github.com/ACDevkit/Kerosene/blob/main/CHANGELOG.md).

🌐 **Website:** [kerosene.gg](https://kerosene.gg) · 💬 **Discord:** [discord.gg/sDN7XhsYy7](https://discord.gg/sDN7XhsYy7) · 🪶 **Fluxer:** [fluxer.gg/FzUNNmdM](https://fluxer.gg/FzUNNmdM)

<sub>Kerosene is free. If you enjoy it, a tip on [Ko-fi](https://ko-fi.com/kerosenemenu) helps keep it maintained.</sub>

