using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace KeroseneSetup
{
    // Where the game is, chosen by the player, for a build whose own settings don't say. Those come first, so it stops
    // counting as soon as the folder is set there. One line for each mods folder.
    sealed partial class Bridge
    {
        string FoldersFile
        {
            get { return Files.Under(discovery.Home, @"vicerpf\game-folders.txt"); }
        }

        Dictionary<string, string> Folders()
        {
            var all = new Dictionary<string, string>(Files.CI);
            try
            {
                // Not with Files.Utf8, as that refuses a file that isn't UTF-8.
                if (File.Exists(FoldersFile))
                    foreach (var line in File.ReadAllLines(FoldersFile).Select(l => l.Split('\t')).Where(l => l.Length == 2))
                        all[line[0]] = line[1];
            }
            catch (IOException)
            {
                // It's asked again.
            }
            catch (UnauthorizedAccessException)
            {
            }
            return all;
        }

        string Chosen(Build b)
        {
            string folder;
            // A damaged line can hold anything.
            return Folders().TryGetValue(b.On.Mods, out folder) ? Try(() => Vicerpf.IsGame(folder) ? Files.Full(folder) : null) : null;
        }

        // The folder comes from Windows' own dialog.
        public object ChooseGame(Dictionary<string, object> m, string folder)
        {
            lock (gate)
            {
                var b = One(m);
                Files.Require(TakesGameMods(b), "The app doesn’t add game mods on " + b.Name + " yet.");
                Files.Require(Vicerpf.IsGame(folder), "The game isn’t in that folder. Choose the one with " + Vicerpf.GameExe + " in it.");
                var all = Folders();
                all[b.On.Mods] = Files.Full(folder);
                Batch.Replace(FoldersFile, Files.Utf8.GetBytes(String.Concat(all.Select(f => f.Key + "\t" + f.Value + "\r\n"))), Files.Digest(FoldersFile));
                return GameMods(m);
            }
        }
    }
}
