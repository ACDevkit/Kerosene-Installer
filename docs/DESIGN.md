# Kerosene Installer: design

The rules for how Kerosene Installer 2.0 looks, moves and talks. Read this before changing any of it. The interface is
in `ui`: `app.css` has every colour and size, `flame.js` the fire, `pages.js` the pages.

## The idea

The app is part of Kerosene. It looks like the menu and kerosene.gg, only louder.

- **Kerosene leads, playing comes with it.** The app opens on Kerosene: its version, whether it's up to date, and where it's installed. Play is always one press away, and it's the big button when nothing needs doing.
- **One loud thing at a time.** On Home, on Play and while files are written, that's the fire. On every other page it's the big button, and the fire steps back.
- **Real things, not decoration.** The page shows the player's own emulators, versions, mods and saves. The fire is the only decoration, and it also shows what the app is doing.
- **No pictures of the game or its menu**, in the app, the README or designs.
- **No template looks.** No Welcome page, small capitals above titles, rows of icon cards that say nothing, strings joined by dots, stock Windows controls, glows or gradient text.

## The frame

- **The rail** on the left has the logo, six pages and the Ko-fi card. The page you're on has a 4 px accent bar on its left edge, as the selected row has in the game's menu. A number beside Emulators says how many can be updated.
- **The bar** at the bottom is on every page. On the left it says what's going on, on the right is the big button.
- **The big button is the next step**, chosen from what's there: Install Kerosene, Update Kerosene, Play, or Review with mods picked. While files are written or vicerpf downloads it's the progress bar, and while the game runs it's the clock.
- **At most two buttons in the bar.** The one beside it is the other thing people come for, usually Play or Cancel.
- **Two kinds of page.** Home, Play, progress and results have the fire behind one big title. All others are plain: a title, then rows on a quiet background.
- **Small windows.** Under 860 px wide the rail becomes a row on top, and under 560 px the bar gets two lines. With large text in a low window, the bar keeps only its buttons. Nothing ever scrolls sideways.

## Colours

| Name in `app.css` | Value | Use |
| --- | --- | --- |
| `--base` | `#0D0918` | Rail, bar, search fields, the dark behind the fire |
| `--surface` | `#150F22` | Plain pages |
| `--raised` | `#1E1630` | Rows, cards, dialogs |
| `--hover`, `--press` | `#2A2040`, `#3A2D58` | The same things under the pointer, and pressed |
| `--line` | `#FFFFFF1F` | Dividers |
| `--text` | `#F3EFF8` | Text, at least 10:1 |
| `--muted` | `#ADA4BE` | Second lines, at least 5:1 |
| `--faint` | `#978EAA` | Paths and small notes, at least 4.5:1 on everything but a pressed row |
| `--accent` | `#FF1F5A` | What's selected or ticked, and the main button on a page |
| `--good`, `--warn`, `--bad` | `#6FE3BF`, `#FFB547`, `#FF7D8F` | Always with words, never by colour alone |
| `--on` | `#160F20` | Text on the accent, the gradient and light surfaces |
| `--brand` | `#FF5A1F`, `#FF1F5A`, `#F0126C` | The big button and its progress. Nothing else |

- **The gradient is a flat fill**, never on text and never a glow. The rail's selected row fades out in the accent, and pages with the fire darken behind their text. Those are the only other gradients.
- **Depth comes from lightness.** There are no shadows. The one exception is a thin dark edge on the percentage while the big button fills, so it can be read on both halves.
- Text over the fire sits on a dark plate, except the big title. The fire burns lower there instead.
- **With a Windows contrast theme** the system's colours take over, the fire is off, and cut shapes get a full border.

## Type

The fonts are kerosene.gg's, as static files renamed the way the OFL asks (`fonts/OFL.txt`).

| Style | Font and size | Use |
| --- | --- | --- |
| Name over the fire | Kerosene Display, 60 to 144 px with the window, less for long names | One on Home, Play and results |
| Page title | Kerosene Display, 44 px | One per plain page |
| Big button | Kerosene Display, 38 px, or 27 px for longer words | The bar |
| Section | Kerosene Sans Wide, 16 px | |
| Button | Kerosene Sans Wide, 14 px | |
| Text | Kerosene Sans, 16 px, second lines 14 px | |
| Paths, keys, codes | Kerosene Mono, 13 px | |

- **Kerosene Display is always capitals, and only for the few big words**: titles, the big button and its neighbour, a dialog's title, version numbers on tiles, and the title in an empty box. Everything else is sentence case.
- **Nothing is under 13 px.** Text size in Settings makes the whole page 125, 150 or 200% as large.

## Shapes and the cut

Everything is square. The one other shape is the cut: a corner taken off at 45 degrees, from the logo.

| | Which corners | Size | On what |
| --- | --- | --- | --- |
| **The cut** (`--cut`) | Top left and bottom right | 14 px | Only the two buttons in the bar |
| **The nick** (`--nick`) | Bottom right | 12 px | Things you open as a whole: tiles, the What's new strip, Workshop cards, the Ko-fi card. Also the short message at the bottom |

- **Always 45 degrees, always these two sizes.** Both come from their variable, never typed in again.
- **Rows, fields, normal buttons, tabs, panels and dialogs aren't cut.** If everything is cut, the cut stops saying "press this".
- **A cut takes the outline with it**, so on a cut shape the focus ring is drawn inside.
- **No rounded corners**, except 3 px on key caps. The window's own corners are Windows'.
- Icons are drawn with a 2 px line, 20 px large, on their own. Never in a coloured circle or square.
- Rows are 4 px apart, buttons 8 px, and a page has 40 px on each side.
- **Everything you press is at least 44 px high.** The exceptions are 40 px: the line of facts over the fire, and the window's own buttons.

## The fire

One sheet of flat triangles, coloured by heat, from the dark of the page to pale yellow. It's drawn by `ui/flame.js` with no pictures and no library. This look is settled: its colours, shapes and default stay as they are.

- **It shows what's happening.** `flame.level` says how high it burns:

  | When | Level |
  | --- | --- |
  | Nothing is going on | 0 |
  | Something finished | 0.16, after one shock |
  | The game is starting, then running | 0.6, then 0.3 until it rests |
  | Files are being written | 0.45, rising to 1.2 with the progress |

- **It changes shape.** Kerosene has its own, the wing, and goes through the others from there. Each emulator starts from another one, so Play looks different for each.
- **It reacts, and is never needed.** It leans to the pointer, trails behind it, and a press sends a shock through it. Controls throw a few sparks when reached by mouse, keyboard or controller. Nothing can only be found or understood through the fire, and screen readers don't hear of it.
- **Words come first.** It burns lower on the left, where the text is, and parts around the big title and the window's buttons. On plain pages it's covered nine tenths and has no embers.
- **No fast flashing.** Quick presses share one shock, so there are never more than three in a second.
- **Four settings:** Wild (the default), Calm (slower, and it doesn't change by itself), Still (one picture) and Off. Following the mouse can be turned off on its own.
- **It gives way to the game.** Nothing is drawn while the window is hidden, or from a few seconds after the game starts. Behind another window it draws at most 20 pictures a second, and at most 30 on plain pages and when little happens.
- **It fits the PC.** It measures itself, and if it's slow twice it takes a step down: fewer pixels, then fewer pictures a second and embers. It remembers the step and tries a better one later. Without a usable graphics card it's drawn in a simpler way.

## Motion

Outside the fire, things move only to answer you or to show progress.

| What | How long |
| --- | --- |
| Colour under the pointer, a switch | 0.12 s |
| A new page slides in 8 px, a short message | 0.16 s |
| Progress catches up | 0.2 s |
| A piece moves along the big button while nobody has a number | 1.4 s |
| The fire steps back for a plain page | 0.35 s |

- **Nothing waits for an animation.** A page can be used from its first moment.
- **Only a new page slides in.** One that updates itself stays put, with the scroll and the focus where they were.
- **A percentage is always a real one**: bytes, files, or what vicerpf says. Without one, the button says Working and the words beside it name the step.
- **Nothing loops**, except the check icon while it's checking, the piece on the big button, and the Ko-fi card's flame under the pointer.
- Only place, size, colour and see-through change, never the layout.
- **With animations off in Windows**, or the background on Still or Off, all of this stops too. Everything still says what it does in words.

## Words

- **Sentence case**, except what's set in Kerosene Display.
- **Buttons name the outcome:** Install, Update, Repair, Uninstall, Add, Restore. The big button keeps its name while a box is still missing, never *Next*. No arrows or ticks in place of words.
- **One word per thing.**
  - *Kerosene Installer* is the app's name, *the app* in sentences. It does more than install, and the words around the name say so. *Launcher* only ever means an emulator's own.
  - *Emulator* is a place Kerosene can go.
  - *Addon* and *theme*, and *mod* for both. A *game mod* changes the game's own archives, and is always called that.
  - *Backup* for anything that can be restored, *saves* for the player's progress.
- **No filler.** No "Welcome", "seamless", "you're good to go" or "Oops".
- **Errors say what happened, whether anything changed, and what to do next.**
- **Real values over counts.** "It has 0.14.5", not "249 files are old".
- **Never call an emulator unsupported when only Play is missing.** Say what does work.

## Asking and answering

- **Every question comes before the work.** One review shows where, what and every file change. Nothing interrupts writing except Cancel, which puts every file back.
- **Only what applies is asked.** The licences are accepted once. Boxes for addons and replaced files appear only when they matter. Uninstalling has none: its review is the question, and its button the answer.
- **A button that can't be pressed says why** in the bar beside it. If a box is missing, the button is dark but stays pressable, and leads to it.
- **What has to be ticked is right above the button**, docked at the bottom of the page. Nobody scrolls to find out why they can't go on, and a short message shows at the top there, so it never covers it. In a very low or narrow window it's at the end of the page, and the button goes there.
- **A review is about what it was started for.** One emulator shows as one, with a button to add others. The full list opens only when it's asked for.
- **What can be done comes before facts.** An emulator's page starts with its actions, all visible in a normal window, and its details are below.
- **Options are where the thing is.** Every emulator's tile has a button to its page, on Home and Play, and every mod has its own bin.
- **Long lists start short or can be searched**, and the search stays in reach.
- **No dead ends.** The app does what it can do itself, with a backup, and never says to move or delete a file by hand. Every copy can be uninstalled, also one it didn't put there.
- **Done goes back to where it was started**, and Back says where it leads.
- **Back keeps choices**, and lands on the row you came from.
- **Dialogs are drawn in the window**, with one title, a few words and at most one main button. Only choosing files and folders uses Windows' own.
- **Empty pages show the way on:** what was looked for, and a button for the next step.
- **Links are buttons** with an icon or an edge, not underlined white text. An arrow out of a box means it opens the browser.
- **For everyone.** The focus ring is white, 2 px, and dark on the big button. Every control has a name for screen readers, and everything works by keyboard and controller.
- **The app never closes the game**, and never offers, links to or helps find game files.

## The Ko-fi card

One small card at the foot of the rail, in place of the version. It's always there, so it never has to ask.

- **No pressure.** No pop-ups, badges, goals, counters or reminders, and nothing after an update or a session. It says "Fuel Kerosene", what tips are for, and that it's free either way.
- **Quieter than the work.** It's in the rail's own colours. The gradient button stays the brightest thing in the window. The flame is lit once when the app opens, then only moves under the pointer or focus.
- **Ko-fi's own cup, unchanged** (`art/kofi.png`), so people know where it leads. Only the flame behind it is ours.
- **Easy to hide:** Settings, Look, Ko-fi card. A plain link stays under About.
- In a low window it's one line, in a narrow one only the cup.
- It only opens `ko-fi.com/kerosenemenu` in the browser. The app loads nothing from Ko-fi and counts nothing.

## Saves

One page called "Saves", with two tabs. **Game progress** is the player's own saves, with Back up now, Restore and Delete. **Kerosene backups** lists the files the app replaced, with Open the folder on top and Restore on each one. The page never says who makes the automatic backups (ViceHook does): players don't need it. The app never offers or links to save files to download.

- **Two kinds, one list.** ViceHook's copies are only read, never changed or deleted. The app's own are in `%LOCALAPPDATA%\Kerosene\Setup\Progress backups`, outside ViceHook's folder, because ViceHook deletes the oldest over 10. The app never deletes one by itself.
- **Restoring can be undone.** What's there now is backed up first, whole and checked. The old saves are put beside the current ones and the two folders are swapped. A crash or power cut leaves the old or the new, never a mix, and the next start tidies up.
- **Not while a game runs.** Any game stops it, not only the emulator it's for, and so does a restore ViceHook still has waiting. The app never closes the game.
- **Restoring Kerosene is a task like an update:** the same review, progress, cancel and result, and a backup of what's there now. It puts an emulator back as it was at that moment, also past later changes. Settings and mods the player changed since stay, and the review says so. Other emulators in the same backup can be left out. There's no Restore when Kerosene wasn't there before: that's what Uninstall is for.
- **It stops when it isn't sure:** a damaged backup, a link in the folder, a save that's only online, or too little space. The message says nothing was changed.

## Addon switches

- **Kerosene's own list, not a second one.** A switch edits `addon_disabled` in Kerosene's `settings.ini`, the same list its menu in the game uses, so both always agree. No addon file is moved, renamed or deleted.
- **The id comes from the addon's file,** read and never run. An old addon without one can be switched after the game ran with it once. A plugin that isn't a Kerosene addon has no switch, and the row says why.
- **The game has to be closed,** because it writes the same settings. The message says where the switch is in the game.
- **What an addon needs is said.** With Camera Kit off, Stunt Cam says it waits for it.

## Themes and menu settings

- **The same settings as in the game.** "Start in it" and the five switches change Kerosene's `settings.ini`, one safe write each, with every other line as it was. The game has to be closed, and the message says where to change it while playing.
- **Every look can be undone.** Kerosene's own six looks are one row at the end, so there's a way back after picking a theme. A theme with several looks asks which.
- **A switch that can't do anything waits.** With the Workshop off, its three switches are greyed out, and come back as they were. A Kerosene from before the Workshop doesn't show them.

## Your own files

- **Drop anywhere.** A file dropped on any page goes on the same list as Workshop mods. Dropped on a review, it joins that review. While files are being written, a drop does nothing.
- **Checked first, and as it was checked.** Each file is read into memory and checked before it's listed, and that copy is what gets installed. One that can't be used is named with the reason, and the others stay.
- **No surprises between two copies.** Kerosene runs one addon of each id, so the same addon under another file name is refused, and the message says which file is in the way. Replacing a file has to be ticked, and the old one is backed up.
- **Removed like any other mod.** Your own and the Workshop's go on the same review, which names each one and says which are yours. Every file is backed up first, and Saves puts them back.
- **What an addon saved stays.** As in Kerosene's own menu, its settings and files are only removed when that box is ticked. The box shows how much is there and in which folders.
- **No broken start.** If Kerosene starts in a theme that goes, it starts in Vice Violet instead, and the review says so. It also says when another addon needs one that goes.

## Game mods

- **On the Mods page, not one of its own.** Files are dropped there already, and it's where players look for a mod. The section only shows on builds that can load them.
- **vicerpf is its own program, and the page says so.** It never comes with the app, and the first download is only made when asked. Later the newest one is fetched when a mod is added, switched on or rebuilt, and the review says so.
- **A review for each one.** They don't go on the list with addons and themes, because undoing works differently: vicerpf puts its own part back, and there's no backup of archives that can be 28 GB. The review says that instead of promising a backup. If you choose another emulator while the app is still reading the file, it asks before it opens the review there.
- **Buttons, not switches, for on and off.** Every change builds archives again, so it gets a review and progress like any other task.
- **Problems are said where the mods are listed:** two that change the same file, a game that was updated, a mod loader that's gone, and a change that isn't finished.

## Keyboard and controller

- **One way to move.** Arrows, the D-pad and the left stick go to the nearest control that way. Where there's only text for a while, the page scrolls so it can be read. The white ring always shows where you are.
- **Hints only for what's in use.** With a controller, the bar and each dialog name its buttons, and the big button carries Y. With a keyboard, Ctrl K shows beside the search. With a mouse there are none. A nudge of the mouse doesn't count, moving it does. With very large text in a small window, only the hint on the big button stays.
- **Its own names.** Xbox, PlayStation and Nintendo controllers each get their own letters or signs. One that passes itself off as an Xbox controller, as Steam and DS4Windows do, gets Xbox letters.
- **Lists open as a dialog.** Enter, Space or A opens it, and arrows on a closed list go past it, so nothing changes by accident. The mouse gets Windows' own list.
- **Nothing is pressed unseen.** If the selected control has scrolled away, A brings it back first.

## The app's own update and the Start menu

- **Nothing by itself.** The home page says when a newer version is out, and it's downloaded only when asked. The dialog shows how much is here and can be cancelled until the download is whole. If anything goes wrong, this version stays, and the message links to the download page.
- **One row that says what's there.** The Start menu row in Settings reads differently when the app is there already, when an older one is, and when a newer one is. It never puts an older version over a newer one.
- **One name.** The window, the shortcut, Installed apps, the file and the product name inside it all say Kerosene Installer. 1.5.0 only accepts an update that calls itself that.
- **Only one, always the newest.** The folder, the shortcut and the entry in Installed apps have been the same since 1.0.0, so a newer version takes the older one's place. A signed release does it by itself and says so. A build someone tries out asks first.
- **A deleted shortcut stays away** when the app updates. Settings offers to put it back. One in a folder of the player's own counts as there.
- **Opening the app never brings up an older one.** If an older version is open, the new one asks to close it and then goes on.

## Everything 1.5.0 does

Compared with [GUIDE.md](GUIDE.md) and its window. These came over from it:

- **An install asks two things about Kerosene's menu**, in the review: update checks and the Workshop. Emulators that are set differently stay so unless the box is ticked. The other switches wait in Settings.
- **What a picked addon needs comes along.** The review names it and what needs it. It can't be left out on its own, and goes when nothing needs it.
- **Start in a theme while adding it.** One list in the review, with every look of a theme pack.
- **An update is only a newer version that fits** the Kerosene on that emulator. A mod that was taken off the Workshop says so where it's installed, with why.
- **A copy without a version** can be installed over, after a warning. One in a folder its emulator no longer loads is moved over. One its launcher doesn't start says so.
- **An addon from a file shows its SHA-256.** Folders named `Addons` and `Themes` beside the app get a button, only when there's something in them.
- **The Start menu is offered once**, on a PC where the app isn't there or an older one is. It waits until Home or Play is open with nothing else going on, and closing the app without an answer isn't one. A no to 1.5.0 doesn't count, and uninstalling forgets the answer.
- **The log is safe to share:** codes and times, with a button that copies it.

*Update Kerosene: As soon as it's out* uses the same review. It goes ahead by itself only when there's nothing to agree to, and never with the game open.

Different on purpose: the licences are accepted once and not each time, a folder is chosen in Windows' own dialog, where a path can be pasted, and settings are changed for one emulator at a time.

## Left out, and why

From the comparison with Setup 0.1.5, the community's version (mokkamokacaffe/Kerosene-Setup). Its private log, stricter Workshop checks and in-game Workshop switches came over from it. These didn't:

- **The MSI.** The app changes files in folders the player chooses. An EXE does that with no admin rights and nothing to keep in step with Windows Installer.
- **BouncyCastle.** Its DLL has to ship beside the EXE. The app's own Ed25519 is checked against RFC 8032 and the real catalog.
- **Reading the Workshop's web page.** Its markup can change at any time, and the signed list already has everything that's needed.
- **Refusing copies installed by hand, and edited files.** The app follows the game: a copy is taken over only with approval, and every replaced file is backed up.
