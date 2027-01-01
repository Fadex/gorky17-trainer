using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Gorky17Trainer
{
    // Finds the installed copies of the game.
    internal static class GameFolders
    {
        // The most likely one first
        public static List<string> Find()
        {
            var places = new List<string> { AppDomain.CurrentDomain.BaseDirectory };
            using (RegistryKey hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32))
            {
                places.Add(Read(hklm, @"SOFTWARE\Metropolis\G17", "dst"));    // GOG and Steam both write this
                places.Add(@"C:\Program Files (x86)\GOG Galaxy\Games\Gorky17");
                places.Add(@"C:\GOG Games\Gorky 17");
                foreach (string library in SteamLibraries(Read(hklm, @"SOFTWARE\Valve\Steam", "InstallPath")))
                    places.Add(Path.Combine(library, @"steamapps\common\Gorky 17"));
            }
            var result = new List<string>();
            foreach (string place in places)
            {
                if (!Patcher.IsGameDir(place)) continue;
                string dir = Path.GetFullPath(place).TrimEnd('\\');
                if (!result.Exists(r => r.Equals(dir, StringComparison.OrdinalIgnoreCase))) result.Add(dir);
            }
            return result;
        }

        // "Steam", "GOG" or "" if it cannot be told
        public static string Store(string dir)
        {
            if (dir.IndexOf(@"\steamapps\", StringComparison.OrdinalIgnoreCase) >= 0) return "Steam";
            return Directory.GetFiles(dir, "goggame-*").Length > 0 ? "GOG" : "";
        }

        // The OpenGorky.exe that is changed together with the game in this folder, or null. It can be anywhere,
        // so the choice is kept in a small file next to the game.
        private const string OpenGorkyFile = "trainer_opengorky.txt";

        public static string OpenGorky(string dir)
        {
            string file = Path.Combine(dir, OpenGorkyFile);
            string path = File.Exists(file) ? File.ReadAllText(file).Trim() : "";
            return path == "" ? null : path;
        }

        public static void SetOpenGorky(string dir, string exe)
        {
            string file = Path.Combine(dir, OpenGorkyFile);
            if (exe != null) File.WriteAllText(file, exe);
            else File.Delete(file);
        }

        // A copy where people usually unpack it: next to the trainer or the game, on the desktop or in the downloads. Null if there is none.
        public static string FindOpenGorky(string game)
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string trainer = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            var places = new List<string> { game, trainer, Path.GetDirectoryName(trainer), game == null ? null : Path.GetDirectoryName(game),
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Path.Combine(home, "Downloads") };
            foreach (string place in places)
            {
                if (string.IsNullOrEmpty(place) || !Directory.Exists(place)) continue;
                try
                {
                    var folders = new List<string> { place };
                    folders.AddRange(Directory.GetDirectories(place));
                    foreach (string folder in folders)
                        if (File.Exists(Path.Combine(folder, OpenGorkyExe.FileName))) return Path.Combine(folder, OpenGorkyExe.FileName);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return null;
        }

        private static string Read(RegistryKey root, string key, string name)
        {
            using (RegistryKey k = root.OpenSubKey(key)) return k == null ? null : k.GetValue(name) as string;
        }

        // Steam itself and the library folders on other drives
        private static List<string> SteamLibraries(string steam)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(steam)) return result;
            result.Add(steam);
            try
            {
                string list = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
                if (File.Exists(list))
                    foreach (Match m in Regex.Matches(File.ReadAllText(list), "\"path\"\\s+\"([^\"]+)\""))
                        result.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            }
            catch (IOException) { }                     // the button is still there
            catch (UnauthorizedAccessException) { }
            return result;
        }
    }
}
