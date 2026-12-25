# Kerosene Installer: design plan and design system

This is the plan behind Kerosene Installer 1.0 and the rules the Windows app and the HTML preview follow. Read it before changing
how the installer looks or what it says.

## What was wrong with 0.1.0

The engine was solid: verified packages, a review before writing, backups, rollback, receipts. The surface read as a
generic template rather than as Kerosene:

| Problem | Why it hurt |
| --- | --- |
| "Welcome to" plus a gradient-filled headline | The two most common tells of generated UI. Microsoft's wizard guidance also says to drop Welcome pages: people click through them unread. |
| A "GET STARTED" / "STEP 3 OF 5" eyebrow in tracked capitals | Template chrome that carries no information |
| Three icon-title-description cards with Unicode glyphs (＋ ◇ ↻) for icons | The stock feature-card grid, with icons that weren't icons |
| Middle-dot strings ("8 locations found · 7 installed · Replaced files are backed up.") | Template meta line; hard to scan |
| Light Windows checkboxes, a stock Expander, classic scroll bars and MessageBox dialogs | Default controls clashing with a dark custom window |
| A decorative art panel taking 37% of every page, while paths wrapped over three lines | Space spent on decoration rather than content |
| A disabled primary button that turned brown | Looked broken |
| Arrows in buttons ("Next   →", "Finish   ✓") and "You're good to go!" | Filler and decoration in the commit path |
| Purple-tinted surfaces and a pink-orange glow nowhere else in Kerosene | Off-brand: kerosene.gg uses square shapes, condensed capitals and the logo gradient only as a flat fill |

## The concept: the installer is part of Kerosene

The installer should feel like the menu and kerosene.gg, which people already know. It doesn't need its own look.

- **Type from kerosene.gg.**
  - Big Shoulders, uppercase, for one title per page (the Kerosene Display instance).
  - Archivo for everything else (Kerosene Sans).
  - JetBrains Mono for paths, hashes and keys (Kerosene Mono).
  - The files are static instances of the site's variable fonts, renamed as the OFL asks for modified fonts. Licences are in `fonts/OFL.txt` and the installer's notices.
- **The rail is the menu.**
  - The left rail shows the sunset art behind a stack of steps drawn like menu rows.
  - The current step has the accent bar on its left edge, as the selected row does in game.
  - Finished steps get a check; later steps are dimmed.
- **Square geometry.**
  - 0 px on surfaces, 2 px on controls, 3 px on key caps, as on the website.
  - No shadows inside the window. Depth comes from surface lightness.
- **The gradient as a flat fill only.**
  - It appears on the logo, the primary button and the progress fill.
  - Never on text, never as a glow.
- **Real things, not decoration.** The first screen lists the emulators the installer found and what it will do to each.

## The rail's moving wall

The rail shows Kerosene itself: real panels of the in-game menu (cut from `art/kerosene-menu-showcase.png` and
`art/kerosene-vehicles-weapons.png`) drifting slowly up and down, the way the Workshop's header on kerosene.gg drifts its
listings' pictures.

**How it moves**
- Two columns, tilted −6°.
- Each column's panels repeat once, and the column moves exactly one set's height, so the loop has no visible join.
- The columns run at different speeds (about 70 and 95 seconds per loop) and in opposite directions.
- Quiet on purpose: low contrast, faded into the rail's base wherever the steps and the footer are, no glow, nothing
  flashes.

**When it stops**
- When Windows' "Show animations" setting is off (`SystemParameters.ClientAreaAnimation`).
- While the window is minimised or not in front.
- During an install.
- There's no pause button: the rail's foot holds only kerosene.gg, by choice. [WCAG 2.2.2](https://www.w3.org/WAI/WCAG22/Understanding/pause-stop-hide)
  asks for a way to pause background motion that runs for more than five seconds. Here, Windows' "Show animations"
  setting is that way.
- Windows contrast themes don't show the wall at all.

**Cost**
- Panels are cut to their on-screen size at build time (`preview/package.cjs`), so WPF never scales the 3,000-pixel
  sources every frame.
- The animation runs at most 30 frames a second: slow movement looks the same at 30 as at 60.

## Design tokens

| Role | Value | Use |
| --- | --- | --- |
| `Base` | `#0D0918` | Rail, title bar |
| `Surface` | `#150F22` | Page |
| `Raised` | `#1E1630` | Rows, fields, dialogs |
| `Hover` | `#2A2040` | Hover and pressed rows |
| `Line` | `#FFFFFF1F` | Dividers, field borders |
| `Text` | `#F3EFF8` | Primary text (about 92% white) |
| `Muted` | `#ADA4BE` | Secondary text, 7:1 on Surface |
| `Faint` | `#8C839E` | Captions, 4.6:1 on Surface |
| `Accent` | `#FF1F5A` | Selection bar, focus ring, checked boxes, links |
| `Brand` | `#FF5A1F → #FF1F5A → #E0007F` | Primary button and progress fill only |
| `Good` | `#6FE3BF` | Always with a check glyph or words, never colour alone |
| `Warn` | `#FFB547` | Always with a warning glyph |

The type ramp is fixed:

| Style | Font, size and line height | Use |
| --- | --- | --- |
| Page title | Kerosene Display, 34/34, uppercase | One per page |
| Section | Kerosene Sans SemiBold, 15/20 | |
| Body | Kerosene Sans, 14/20 | |
| Caption | Kerosene Sans, 12.5/18 | |
| Mono | Kerosene Mono, 12/16 | Paths, hashes |
| Buttons | Kerosene Sans Wide Bold, 14 | |

Spacing uses the 4 px grid: 4, 8, 12, 16, 24, 32. The page has 36 px side padding, rows have 12 by 16 px padding, and
buttons sit 8 px apart.

## Rules for words

- **Sentence case** everywhere except the page title, which is the brand's display capitals.
- **Name the outcome on commit buttons**: Install, Update, Repair, Uninstall, Add to Kerosene. Use Next only for steps that commit nothing. No arrows or ticks in labels. After the work is done, Cancel becomes Close.
- **One term per thing.**
  - *Kerosene Installer* for the app's name, *the installer* in sentences. Not "Setup" (its old name) or "launcher": it doesn't start the game.
  - *Emulator* for a place Kerosene can go.
  - *Addon* for a plugin.
  - *Theme* for a theme.
  - *Copy* only in "copy of Kerosene".
- **No filler.** No "Welcome", "seamless", "you're good to go" or "Oops". Errors say what happened and what to do next.
- **Progress lines start with a verb and sit above the bar**: "Backing up 3 files…". Detail goes in the report, not the window.
- **Real values over counts.** Say "LARP: update 0.13.1 to 0.14.1", not "249 file changes".

## Interaction rules

- The first page does work: emulators found, their state, and one dominant action chosen from that state (Update when a copy is older, Install when one has no Kerosene, the Workshop when all are current). See "The first page" below.
- Every question comes before the commit. Nothing interrupts writing except Cancel, which rolls back.
- Back keeps choices, as before. Esc goes back, or closes on the first page. Enter presses the primary button when focus isn't on a control.
- Disabled primary buttons say why, in the footer beside them.
- **Dialogs are drawn in the window**, in the same style as the pages (no system MessageBox). The window keeps the native shadow, snapping and Windows 11 corners, using WindowChrome and DWM.
- **Accessibility.**
  - Keyboard focus shows a 2 px accent ring.
  - With a Windows contrast theme on, every brush switches to SystemColors.
  - Every control has an automation name.
  - Animation follows the system's animation setting.

## Scope of 1.0

1. **Visual system.** Fonts, tokens and templates for buttons, checkboxes, toggles, fields, tabs, scroll bars, progress and dialogs, all in `src/Style.cs`.
2. **Shell.** WindowChrome title bar, the menu-style rail with its steps, a fixed footer and an in-window dialog layer.
3. **Pages rewritten.**
   - **Home:** emulators found and the best next action.
   - **Licence**
   - **Emulators:** selectable rows with a state tag and a one-line mono path.
   - **Addons, themes and updates:** the Workshop first, as its own panel with Browse themes and Browse addons; your own files second, in a slim strip you can drop onto (Add files…, Add folder…, Find nearby); then typed rows and toggles.
   - **Review:** what happens per emulator, warnings with approval boxes, the full file list in a dialog.
   - **Installing:** stages, a determinate bar, Cancel and roll back.
   - **Done:** the key per emulator, controller combo, Open mods folder.
   - **Manage:** an installed-copies table and actions.
4. **Themes.** Add a theme as a `.ini`, a theme folder or a Theme Studio export ZIP. The installer puts it in `mods\Kerosene\themes\` the way Kerosene finds it, and can make it the theme Kerosene starts in (`theme_file`, plus `holiday_2026=1` so the holiday start doesn't override the choice).
5. **ZIP drops.** Addon and theme ZIPs are read in memory with the existing path, type and size rules. Nothing is extracted until the reviewed batch is written.
6. **The Workshop.**
   - Browse kerosene.gg's signed list, verified with Ed25519 against the key built into Kerosene.
   - Install, update and remove items under the game's rules, and write the game's own `installed.json` records.
   - The installer only contacts kerosene.gg when the player opens the Workshop.
7. **The latest Kerosene**, looked up on GitHub while the emulators are, and never waited for longer than a few seconds after them. Kerosene 0.15.0-alpha is bundled for when there's no answer (checksums verified against the release and GitHub's asset digests).
8. **The Americas Launcher's emulators.** Found from its settings, its release notes on disk and its usual folders, read only. Where it has two of one emulator, the page says which one it starts.
9. **Application manifest.** asInvoker, Per-Monitor V2 DPI, Windows 10/11, long paths.
10. **The HTML preview** follows the same design and gains the theme flow.
11. **An app on the PC, by choice.** One question after the first scan, then only in Help. A per-user copy, a Start menu shortcut and an Installed apps entry (`src/Desktop.cs`), all or none. A newer download refreshes the copy when it's opened.
12. **Updates to the installer itself**, offered by one icon in the title bar (`src/SelfUpdate.cs`). See below.
13. **Tests** cover the theme and ZIP rules, and render every desktop page to `dist\desktop-*.png` for review.

## What came from Setup 0.1.5 (mokkamokacaffe/Kerosene-Setup)

Setup 0.1.5, the community repository, was compared with this version in full.

**Ported, adapted to this design and code:**
- The privacy-safe installation log (`SetupLog`) and a way to see and copy it.
- Inputs pinned at review (`Batch.ExpectUnchanged`): an addon-only install stops if `Kerosene.asi`, `ViceHook.dll` or `version.txt` change before it's written.
- **Workshop safeguards:**
  - byte checks on downloaded `.asi` and `.dll` files;
  - no file shared between two Workshop items;
  - no hand-installed addon overwriting Workshop files;
  - no downgrades;
  - version and conflict checks on requirements;
  - two-part versions such as `1.0` accepted;
  - the signed list fetched again at review, so a changed or revoked pick is caught;
  - a refused list that reuses the sequence number of one already seen;
  - the verified list written to the game's Workshop cache, with `workshop_sequence` kept current.
- The in-game Workshop switches (turn it on, check at start, update themes, update addons), each only available when the switch it depends on is on.
- "Staff pick" badges and a filter, from the signed list's `featured` field. Item pages also say "Checked by the team", from `reviewed`. Every listed release is checked by the team, so a filter for that would change nothing.

**Left out, and why:**
- **The MSI** (WiX, go-msi, embedded UI, Windows registration checks). The installer changes files in game folders the player chooses. An EXE does that with no admin rights and no Windows Installer state to keep in step, and roughly 1,000 lines of packaging code would be needed only to keep the MSI working.
- **BouncyCastle.** Its DLL has to ship beside the EXE. The installer's own Ed25519 is checked against RFC 8032 and the real catalog, and needs no extra file.
- **Reading the Workshop's web page.** That page's markup can change at any time, and the listings it adds can't be installed anyway. The signed list already carries everything the installer needs.
- **The 0.1.5 interface and branding**, the GitHub Pages copies and the repository files. This version has its own design and repository.
- **Refusing hand-installed copies and edited files outright.** The installer follows the game instead: a hand-installed copy is taken over only with approval, and every replaced file is backed up.

## The first page: your emulators

The old first page listed the emulators as a table you couldn't click, under two task rows that each asked you to pick emulators again. It looked interactive and wasn't, which NN/g names as the first thing that makes an interface hard to trust. It's now built around the things people own, the emulators, the way Visual Studio Installer and JetBrains Toolbox list installs.

- **Every row opens.** The whole row is one button that opens the emulator's page. Nothing on the page looks clickable unless it is.
- **Each row carries the one step it needs**, as its own button: Install, Update, or Repair (the preview's damaged copy). A current copy has no button, only the arrow. The footer's primary button is the step most people came for: Update (or Update all), Install Kerosene, or Browse the Workshop when everything is current.
- **Status in words and a glyph**, never colour alone: "Update available: 0.13.1-alpha to 0.15.0-alpha", "Up to date, 0.15.0-alpha", "No Kerosene yet".
- **Rows that need something come first**, then current copies, then emulators without Kerosene.
- **Things that aren't about one emulator** sit in a small command bar above the list, each with an icon and a word: Browse the Workshop, Add a folder…, Search again, Check for updates. This replaces the Manage page.
- **An emulator's page** shows its mods folder (trimmed in the middle, full path in the tooltip, Open in Explorer), the launcher that manages it if there is one, its Kerosene version, the key that opens the menu, and what came from the Workshop. Below that, every task for it, with the one it needs marked. Starting a task here skips choosing emulators.
- **Back lands where you were**: on that emulator's row, not the top of the list.
- **Empty is a way forward**: "No emulators found", what the installer checked, and Choose folder….
- Installing or repairing several at once is still there: Install Kerosene and Update all go through the usual "choose emulators" step.

Sources read for this: Anthropic's frontend-design skill (anthropics/skills), Vercel's Web Interface Guidelines ("no dead zones", "all states designed", redundant status cues), the UI/UX Pro Max and taste skills (anti-patterns that read as generated), the Raycast DESIGN.md in VoltAgent/awesome-design-md (rows of icon, label and one action; surfaces, not shadows), NN/g on recognisable clickable elements, empty states and cards versus lists, Microsoft's list view and collection commanding guidance, and the Visual Studio Installer and JetBrains Toolbox docs.

## Updating the installer itself

- **An icon, not a message.** A download icon in the accent colour appears beside Help when there's a newer installer. It has a tooltip and a name for screen readers, and Help has the same offer in words. No badge count, no animation, no dialog on start.
- **Silence is fine.** When GitHub can't be reached, nothing is shown: the player didn't ask.
- **One question, naming the outcome:** *Update and restart*. The icon is disabled while the installer is working.
- **Never left without an installer.** The old version stays until the new one says it runs, and goes back if it doesn't. A failure says what happened and offers the download page.
- **After the restart**, one line in the footer says which version this is now.

## Not in 1.0

- **Launching the game from the last page.** Every emulator starts the game differently, so the last page shows the key to press instead.
