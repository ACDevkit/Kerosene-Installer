# Adding game mods

Game mods change the game itself, like its textures, sounds or map. The app adds them with [vicerpf](https://github.com/0x000NULL/vicerpf), a free program of its own that builds them into copies of the game's archives. This page goes through adding one, and lists what the app can say on the way and what to do then.

**On this page:** [Before you start](#before-you-start) · [Add one](#add-one) · [Afterwards](#afterwards) · [What it puts in the mods folder](#what-it-puts-in-the-mods-folder) · [When it says something](#when-it-says-something)

## Before you start

- **An emulator that loads them:** LarpCity, VODKA, VIctory, VIctory-NVIDIA, Foxhound, Ocean Drive, or a LARP that's new enough to load mods. On the others there's no **Game mods** section.
- **Kerosene on it.** Game mods don't use it, but the app only adds them where it's installed.
- **The game's folder.** The app reads it from the emulator's settings, and asks you for it if it isn't there. vicerpf reads the game's archives from it, and never writes to them.
- **A mod with a `vicerpf-mod.json` in it,** as a ZIP or a folder. The app can't add one without it.
- **Free space** on the drive with the mods folder. Some of the game's archives are many gigabytes, and each one a mod changes is copied.

## Add one

**1. Close the game and your emulator.** Then open **Mods** and choose the emulator at the top right. **Game mods** is below your addons and themes, under **Installed**.

![Mods, with the Game mods section: two mods, one of them off](guide-game-mods.webp)

**2. The first time, press Get vicerpf.** The app downloads it from GitHub and checks it against the release's checksums.

**3. Press Add a game mod** and choose the ZIP. Or drop the ZIP or its folder on the window. They go in one at a time.

**4. Look over the review.** It names the mod, the emulator and what changes, and **See all** lists every file. A warning is yellow and has a box to tick. Nothing is in the mods folder yet.

![The review: the mod, where it goes, and the files that change](guide-game-review.webp)

**5. Press Add.** It can take a few minutes. Keep the game closed. If you cancel, vicerpf puts back what it changed. If it can't, the app tells you.

![Adding: which archive it's building, and how far it is](guide-game-run.webp)

**6. Press Play.** The mod is in the game from the next start.

![Game mod added, and ready to play](guide-game-done.webp)

## Afterwards

| To | Do this |
| --- | --- |
| **Update a mod** | Add the new ZIP. It takes the place of the one that's there. |
| **Go back to an older version** | Add the older ZIP again. |
| **Play without it for now** | **Switch off** beside it. It stays on the list. |
| **Take it out** | The bin beside it. To get it back, add its ZIP again. |
| **Use them after a game update** | **Rebuild them**, when the page says so. |

Each of these has a review too. The game has to be closed.

## What it puts in the mods folder

| Path | What |
| --- | --- |
| `vicerpf_mods.dll` | vicerpf's mod loader. It gives the game the changed archives. It goes when the last game mod does. |
| `rpf\` | The archives vicerpf built, at the same paths as in the game's folder. An archive of your own that was in the way is kept beside it, with `.kept` at the end of its name. When the mods are gone, take that off again to use it. |
| `vicerpf\` | vicerpf's list, and its copy of each mod's files. |

Don't change anything in `vicerpf\` by hand. To put the game back as it was, remove every game mod in the app. The game's own folder never changed.

**Saves > Kerosene backups** doesn't cover any of this, because the archives are too big to copy each time.

## When it says something

What isn't here comes from vicerpf itself, about that one mod. It says which file or mod it's about.

### On the Mods page

| It says | What to do |
| --- | --- |
| There's no **Game mods** section | The app doesn't add them there yet, or Kerosene isn't on it. Choose another at the top right, or install Kerosene first. |
| **The app needs vicerpf for these**, or **There are game mods on … already** | Press **Get vicerpf**. |
| **The app doesn't know where your game is** | Set the game's folder in the emulator. Or press **Choose folder** and pick the one with `game_scarlett_master.exe` in it. |
| **You chose … as the game's folder** | Nothing, if it's the right one. **Choose another** changes it. As soon as the emulator's own settings have a folder, that one counts. |
| **An earlier change isn't finished** | It was stopped halfway, and vicerpf couldn't put it back yet. Close the game and press **Try again**. |
| **vicerpf took too long to list the game mods** | Close the game and try again. The app gives up after two minutes. |
| **They were built for version … of the game** | The game was updated. Press **Rebuild them**, or the game gets old archives. |
| **The mod loader isn't in the mods folder any more**, or **There's another version of the mod loader** | Press **Rebuild them**. That puts the right one in. |
| **… and … change the same file** | They're both in, and the message says which one wins. If you want the other one, remove it and add it again: the last one added usually wins. |
| **… old archive was open** | Close the game, and anything else that has it open. Then press **Clean up**. |

### When you add one

| It says | What to do |
| --- | --- |
| **Game mods use vicerpf** | Press **Get vicerpf**. The mod's review opens after that. |
| **Not on … yet** | The app only adds them where the mod loader is known to work or loads the same way. Choose another emulator. |
| **Kerosene comes first** | Press **Install Kerosene**, then add the mod again. |
| **Where is your game?** | Press **Choose folder** and pick the one with `game_scarlett_master.exe` in it. The mod's review opens after that. |
| **The game isn't in that folder** | You picked another one. It has to be the folder that `game_scarlett_master.exe` is in, not one above it. |
| **Game mods go in one at a time** | Finish or cancel the review that's open. Then add the next one. |
| **This can't be added** | The app says why. A ZIP without a `vicerpf-mod.json` is read as an addon or a theme. If it's meant for the game itself, ask its author for a version for vicerpf. |
| **That ZIP can't be read** | The download is damaged. Download it again. |

### In the review

| It says | What to do |
| --- | --- |
| **It's made for version … of the game, and yours is …** | It may not work. Look for a newer version of the mod. You can add it anyway, and remove it if it doesn't work. |
| **… requires …, which is not installed** | Add the mod it names first. |
| **… and … conflict** | One of them says it doesn't work with the other. Remove the one you don't want. |
| **None of the files is in a folder named as an archive or texture store of the game** | The mod isn't packed the right way, or it's for another game. Ask its author. |
| **No such entry, so it is added** | The mod brings a file the game doesn't have. Many do that on purpose. |
| **There's an .asi file in it too** | vicerpf leaves that out. If the mod's page says you need it, take it out of the ZIP and add it as an addon of its own. |
| **The mod isn't there any more**, or **That mod isn't on the list any more** | Its ZIP or folder was moved or deleted, or you added another one since. Add it again. |
| **That mod isn't there any more. Open this page again.** Also **… is on already** and **There are no game mods to rebuild** | Something else changed the list, such as vicerpf itself. Open **Mods** again. |
| **This takes the place of …** | You have that mod already. This replaces it. |
| **The … that's there now isn't vicerpf's** | An archive of your own is there. It's kept under the name in the message. |
| **vicerpf couldn't be downloaded** | Check your connection, then press **Try again**. |
| **GitHub can't be reached**, or **The newest vicerpf couldn't be checked or saved, so this uses the vicerpf … that's on this PC** | Nothing. You can go on. |
| **vicerpf_mods.dll stays: it isn't the one this app put there** | Nothing. If you don't use it, you can delete it from the mods folder yourself. |
| **This app needs vicerpf … or newer** | That version isn't out yet. Try again later. |
| **vicerpf's published checksums disagree**, **vicerpf's download doesn't match its checksum**, or **vicerpf's release has no …** | Nothing was changed. Try again later. If it stays, [report it](https://github.com/ACDevkit/Kerosene-Installer/issues). |

### While it works, and after

| It says | What to do |
| --- | --- |
| **Close … and try again** | The game or the emulator is open. Close it. The app never does that for you. |
| **Another program has one of the files open** | Close the game, and any program that has the mod open. Then try again. |
| **There is not enough space on the disk** | Make room on the drive with the mods folder, then try again. |
| **The mod changed since you looked it over** | Its ZIP or folder changed after the review. Review it again. |
| **The game mods there changed since you looked this over** | Something else changed them after the review, such as vicerpf itself. Review it again. |
| **The app couldn't read every file of the game mods there** | Close the game, and any program that uses the mods folder. Then try again. If it stays, check that Windows lets you open every folder inside `rpf` and `vicerpf` in the mods folder. |
| **It was done before it could be stopped** | You pressed Cancel too late, so the mod is in. Remove it if you don't want it. |
| **It's done, but something went wrong at the end** | The mod is in. If there's more after it, that's what went wrong. |
| **The game or another program still has an old archive open** | Close it. Then press **Clean up** under **Mods**. |
| **The mod loader stays, for the files of your own** | Nothing. You have files in the `rpf` or `loose` folder that need it. |
| **The mod loader couldn't be put back**, or **Only the mod loader isn't** | Close the game. If there's a backup, press **Open the backup**, copy `00000.bak` into the mods folder and name it `vicerpf_mods.dll`, in place of the one that's there. If there's no backup, you had no mod loader before. Leave the new one if **Game mods** lists a mod, or if something else put it there since. If not, you can delete `vicerpf_mods.dll` from the mods folder. It does nothing without mods. |
| **It stopped, and the app can't tell whether everything was put back** | Close the game and open **Mods**. vicerpf goes on with it there. |
| **vicerpf stopped before it finished, and didn't say why** | Try again. An antivirus program can do this. If it stays, report it with the log. |
| **This version of vicerpf answers in a way the app doesn't know** | Update the app. |

**The mod is on the list, but not in the game?** Look at the **Game mods** section first: it says when something is wrong there. Then check that you start the same emulator you added it to. If it still isn't there, [open an issue](https://github.com/ACDevkit/Kerosene-Installer/issues) with the log from **Settings > Help and about**. If the mod itself is broken, tell its author.
