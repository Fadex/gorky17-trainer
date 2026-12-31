using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace Gorky17Trainer
{
    // One replaced archive record: where the original data lives and where the patched copy was put.
    internal sealed class Change
    {
        public string Archive;
        public int Index;
        public uint OldOffset, OldSize, NewOffset, NewSize;
    }

    // An archive that got more or fewer files: its beginning was rewritten as a whole.
    internal sealed class Rebuilt
    {
        public string Archive;
        public byte[] OldHead;      // original bytes from the start of the archive; zeros follow if the archive was shorter
        public string NewHash;      // of the same stretch after patching

        public static string Hash(byte[] bytes)
        {
            using (var sha = System.Security.Cryptography.SHA1.Create()) return Convert.ToBase64String(sha.ComputeHash(bytes));
        }
    }

    // What has been patched and with which settings, so it can be undone exactly.
    internal sealed class Manifest
    {
        public const string FileName = "trainer_manifest.txt";

        public Profile Profile = new Profile();
        public Dictionary<string, long> OriginalLengths = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        public List<Change> Changes = new List<Change>();
        public List<ExePatch> ExePatches = new List<ExePatch>();
        public List<Rebuilt> RebuiltArchives = new List<Rebuilt>();
        public OpenGorkyPatch OpenGorky;
        public string OpenGorkySkipped = "";    // what that version keeps as it is

        // The archive as it was before patching, if its list of files was changed; otherwise the file itself.
        public Stream OriginalOf(string archive, Stream file)
        {
            Rebuilt r = RebuiltArchives.Find(x => x.Archive.Equals(archive, StringComparison.OrdinalIgnoreCase));
            if (r == null) return file;
            byte[] bytes = GameArchive.ReadData(file, 0, checked((uint)OriginalLengths[r.Archive]));
            Array.Copy(r.OldHead, bytes, Math.Min(r.OldHead.Length, bytes.Length));
            return new MemoryStream(bytes);
        }

        public void FindOriginal(string archive, int index, ref uint offset, ref uint size)
        {
            foreach (Change c in Changes)
                if (c.Index == index && string.Equals(c.Archive, archive, StringComparison.OrdinalIgnoreCase))
                {
                    offset = c.OldOffset;
                    size = c.OldSize;
                }
        }

        public static Manifest Load(string gameDir)
        {
            string path = Path.Combine(gameDir, FileName);
            if (!File.Exists(path)) return null;
            var m = new Manifest();
            foreach (string line in File.ReadAllLines(path))
            {
                string[] p = line.Split('|');
                if (m.Profile.ReadLine(p)) continue;
                if (p[0] == "archive") m.OriginalLengths[p[1]] = long.Parse(p[2], CultureInfo.InvariantCulture);
                else if (p[0] == "exe") m.ExePatches.Add(ExePatch.FromLine(p));
                else if (p[0] == "opengorky")
                    m.OpenGorky = new OpenGorkyPatch
                    {
                        Path = p[1],
                        OldLength = long.Parse(p[2], CultureInfo.InvariantCulture),
                        NewLength = long.Parse(p[3], CultureInfo.InvariantCulture)
                    };
                else if (p[0] == "opengorky-skipped") m.OpenGorkySkipped = p[1];
                else if (p[0] == "opengorky-exe") m.OpenGorky.Patches.Add(ExePatch.FromLine(p));
                else if (p[0] == "rebuilt")
                    m.RebuiltArchives.Add(new Rebuilt { Archive = p[1], NewHash = p[2], OldHead = Convert.FromBase64String(p[3]) });
                else if (p[0] == "entry")
                    m.Changes.Add(new Change
                    {
                        Archive = p[1],
                        Index = int.Parse(p[2], CultureInfo.InvariantCulture),
                        OldOffset = uint.Parse(p[3], CultureInfo.InvariantCulture),
                        OldSize = uint.Parse(p[4], CultureInfo.InvariantCulture),
                        NewOffset = uint.Parse(p[5], CultureInfo.InvariantCulture),
                        NewSize = uint.Parse(p[6], CultureInfo.InvariantCulture)
                    });
            }
            return m;
        }

        public void Save(string gameDir)
        {
            var lines = new List<string>(Profile.ToLines());
            foreach (var a in OriginalLengths) lines.Add("archive|" + a.Key + "|" + a.Value);
            foreach (var c in Changes)
                lines.Add(string.Join("|", new object[] { "entry", c.Archive, c.Index, c.OldOffset, c.OldSize, c.NewOffset, c.NewSize }));
            foreach (var r in RebuiltArchives) lines.Add("rebuilt|" + r.Archive + "|" + r.NewHash + "|" + Convert.ToBase64String(r.OldHead));
            foreach (var e in ExePatches) lines.Add(e.ToLine());
            if (OpenGorkySkipped != "") lines.Add("opengorky-skipped|" + OpenGorkySkipped);
            if (OpenGorky != null)
            {
                lines.Add(string.Join("|", new object[] { "opengorky", OpenGorky.Path, OpenGorky.OldLength, OpenGorky.NewLength }));
                foreach (var e in OpenGorky.Patches) lines.Add("opengorky-" + e.ToLine());
            }
            string path = Path.Combine(gameDir, FileName);
            File.WriteAllLines(path + ".tmp", lines.ToArray());
            if (File.Exists(path)) File.Delete(path);
            File.Move(path + ".tmp", path);
        }
    }

    internal sealed class Patcher
    {
        public readonly string GameDir;

        public Patcher(string gameDir)
        {
            GameDir = gameDir;
        }

        public static bool IsGameDir(string dir)
        {
            return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, GameData.CommonArchive));
        }

        public Profile AppliedProfile()
        {
            Manifest m = LiveManifest();
            return m == null ? new Profile() : m.Profile;
        }

        public GameData LoadData()
        {
            return GameData.Load(GameDir, LiveManifest());
        }

        // Always starts from the original files, so settings never stack.
        public void Apply(Profile profile)
        {
            Restore();
            if (profile.IsOriginal) return;

            // Everything is prepared in memory first, so a parsing problem leaves the game untouched.
            GameData data = LoadData();
            foreach (IFeature feature in Features.All) feature.Apply(data, profile);

            var manifest = new Manifest { Profile = profile, ExePatches = data.Exe.Patches() };
            if (data.OpenGorky != null)
            {
                manifest.OpenGorky = data.OpenGorky.Patch();
                manifest.OpenGorkySkipped = string.Join(", ", data.OpenGorky.Skipped);
            }
            var patches = new List<KeyValuePair<Change, byte[]>>();
            var ends = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            List<NewArchive> rebuilt = Rebuild(data, manifest);
            foreach (ScriptFile f in data.Files)
            {
                if (f.Text == f.Original || manifest.RebuiltArchives.Exists(r => r.Archive == f.Archive)) continue;
                long end;
                if (!ends.TryGetValue(f.Archive, out end))
                {
                    long length = new FileInfo(Path.Combine(GameDir, f.Archive)).Length;
                    manifest.OriginalLengths[f.Archive] = length;
                    end = Align(length);
                }
                byte[] bytes = GameArchive.Text.GetBytes(f.Text);
                var change = new Change
                {
                    Archive = f.Archive,
                    Index = f.Index,
                    OldOffset = f.Offset,
                    OldSize = f.Size,
                    NewOffset = checked((uint)end),
                    NewSize = (uint)bytes.Length
                };
                ends[f.Archive] = Align(end + bytes.Length);
                manifest.Changes.Add(change);
                patches.Add(new KeyValuePair<Change, byte[]>(change, bytes));
            }
            if (patches.Count == 0 && rebuilt.Count == 0 && manifest.ExePatches.Count == 0) return;

            EnsureGameClosed(manifest);
            manifest.Save(GameDir);   // saved before writing, so an interrupted patch can still be undone
            try
            {
                foreach (string archive in manifest.OriginalLengths.Keys)
                {
                    using (var s = Open(archive, FileAccess.ReadWrite))
                    {
                        foreach (var patch in patches)
                        {
                            if (patch.Key.Archive != archive) continue;
                            s.Position = patch.Key.NewOffset;
                            s.Write(patch.Value, 0, patch.Value.Length);
                            s.Flush();
                            GameArchive.WriteLocation(s, patch.Key.Index, patch.Key.NewOffset, patch.Key.NewSize);
                        }
                    }
                }
                foreach (NewArchive a in rebuilt)
                    using (var s = Open(a.Archive, FileAccess.ReadWrite))
                    {
                        s.Position = a.TailStart;
                        s.Write(a.Tail, 0, a.Tail.Length);
                        s.Flush();
                        s.Position = 0;         // the list goes last: until then the archive still works as before
                        s.Write(a.Head, 0, a.Head.Length);
                    }
                WriteExe(manifest.ExePatches, e => e.New);
                if (manifest.OpenGorky != null) manifest.OpenGorky.Write();
            }
            catch
            {
                Restore();
                throw;
            }
        }

        private sealed class NewArchive
        {
            public string Archive;
            public long TailStart;
            public byte[] Head, Tail;
        }

        // Archives where files were added or removed. They are small (one battle each).
        private List<NewArchive> Rebuild(GameData data, Manifest manifest)
        {
            var result = new List<NewArchive>();
            foreach (ScriptFile marked in data.Files)
            {
                if ((!marked.Added && !marked.Removed) || result.Exists(a => a.Archive == marked.Archive)) continue;
                var removed = new HashSet<int>();
                var changed = new Dictionary<int, byte[]>();
                var added = new List<KeyValuePair<string, byte[]>>();
                foreach (ScriptFile f in data.Files)
                {
                    if (f.Archive != marked.Archive) continue;
                    if (f.Added && !f.Removed) added.Add(new KeyValuePair<string, byte[]>(f.Name, GameArchive.Text.GetBytes(f.Text)));
                    else if (f.Removed) removed.Add(f.Index);
                    else if (f.Text != f.Original) changed[f.Index] = GameArchive.Text.GetBytes(f.Text);
                }

                byte[] original = File.ReadAllBytes(Path.Combine(GameDir, marked.Archive));
                var made = new NewArchive { Archive = marked.Archive, TailStart = Align(original.Length) };
                do
                {
                    // A list longer than the whole original archive pushes the new files further back.
                    if (made.Head != null) made.TailStart = Align(made.Head.Length);
                    using (var tail = new MemoryStream())
                    {
                        made.Head = GameArchive.Rebuild(original, removed, changed, added, made.TailStart, tail);
                        made.Tail = tail.ToArray();
                    }
                }
                while (made.Head.Length > made.TailStart);
                var old = new byte[made.Head.Length];
                Array.Copy(original, old, Math.Min(original.Length, old.Length));
                manifest.OriginalLengths[marked.Archive] = original.Length;
                manifest.RebuiltArchives.Add(new Rebuilt { Archive = marked.Archive, OldHead = old, NewHash = Rebuilt.Hash(made.Head) });
                result.Add(made);
            }
            return result;
        }

        public void Restore()
        {
            Manifest m = Manifest.Load(GameDir);
            if (m == null) return;
            EnsureGameClosed(m);
            if (m.OpenGorky != null) m.OpenGorky.Undo();
            if (IsLive(m))
            {
                foreach (var archive in m.OriginalLengths)
                {
                    using (var s = Open(archive.Key, FileAccess.ReadWrite))
                    {
                        foreach (Change c in m.Changes)
                            if (c.Archive == archive.Key)
                                GameArchive.WriteLocation(s, c.Index, c.OldOffset, c.OldSize);
                        foreach (Rebuilt r in m.RebuiltArchives)
                            if (r.Archive == archive.Key)
                            {
                                s.Position = 0;
                                s.Write(r.OldHead, 0, r.OldHead.Length);
                            }
                        s.Flush();
                        if (s.Length > archive.Value) s.SetLength(archive.Value);
                    }
                }
                WriteExe(m.ExePatches, e => e.Old);
            }
            File.Delete(Path.Combine(GameDir, Manifest.FileName));
        }

        // What the user should know about OpenGorky, or ""
        public string OpenGorkyNote()
        {
            string exe = GameFolders.OpenGorky(GameDir);
            if (exe == null) return "";
            if (!File.Exists(exe)) return "OpenGorky.exe is gone. Select it again under Game folder.";
            Manifest m = LiveManifest();
            if (m == null) return "";
            if (m.OpenGorky != null && !m.OpenGorky.IsPresent()) return "OpenGorky was updated. Press Apply again.";
            return m.OpenGorkySkipped == "" ? "" : "This OpenGorky keeps its own " + m.OpenGorkySkipped + ".";
        }

        // Uses this OpenGorky.exe from now on, or none if null. Settings already in the game move with the choice.
        public void SetOpenGorky(string exe)
        {
            string before = GameFolders.OpenGorky(GameDir);
            if (string.Equals(before, exe, StringComparison.OrdinalIgnoreCase)) return;
            Profile applied = AppliedProfile();
            Restore();
            try
            {
                if (exe != null) OpenGorkyExe.Check(exe);
                GameFolders.SetOpenGorky(GameDir, exe);
                Apply(applied);
            }
            catch
            {
                GameFolders.SetOpenGorky(GameDir, before);
                Apply(applied);
                throw;
            }
        }

        private void WriteExe(List<ExePatch> patches, Func<ExePatch, byte[]> bytes)
        {
            if (patches.Count == 0) return;
            using (var s = Open(GameExe.FileName, FileAccess.ReadWrite))
                foreach (ExePatch e in patches)
                {
                    s.Position = e.Offset;
                    s.Write(bytes(e), 0, e.Old.Length);
                }
        }

        // A manifest is stale if the game files were reinstalled or repaired after patching.
        private bool IsLive(Manifest m)
        {
            int matched = 0, original = 0;
            foreach (var archive in m.OriginalLengths)
            {
                using (var s = Open(archive.Key, FileAccess.Read))
                {
                    var table = GameArchive.ReadTable(s);
                    foreach (Change c in m.Changes)
                    {
                        if (c.Archive != archive.Key) continue;
                        if (c.Index >= table.Count) return false;
                        Entry e = table[c.Index];
                        if (e.Offset == c.NewOffset && e.Size == c.NewSize) matched++;
                        else if (e.Offset == c.OldOffset && e.Size == c.OldSize) original++;
                        else return false;
                    }
                }
            }
            foreach (Rebuilt r in m.RebuiltArchives)
                using (var s = Open(r.Archive, FileAccess.Read))
                {
                    // An archive shorter than its new list can only be one that was not written yet.
                    long length;
                    if (s.Length < r.OldHead.Length && !(m.OriginalLengths.TryGetValue(r.Archive, out length) && length == s.Length)) return false;
                    var head = new byte[r.OldHead.Length];
                    GameArchive.ReadData(s, 0, (uint)Math.Min(s.Length, head.Length)).CopyTo(head, 0);
                    string now = Rebuilt.Hash(head);
                    if (now == r.NewHash) matched++;
                    else if (now == Rebuilt.Hash(r.OldHead)) original++;
                    else return false;
                }
            if (m.ExePatches.Count > 0)
                using (var s = Open(GameExe.FileName, FileAccess.Read))
                    foreach (ExePatch e in m.ExePatches)
                    {
                        ExePatch.State state = e.Check(s);
                        if (state == ExePatch.State.Unknown) return false;
                        if (state == ExePatch.State.Patched) matched++;
                        else original++;
                    }
            return matched > 0 && matched + original == m.Changes.Count + m.ExePatches.Count + m.RebuiltArchives.Count;
        }

        private Manifest LiveManifest()
        {
            Manifest m = Manifest.Load(GameDir);
            return m != null && IsLive(m) ? m : null;
        }

        private FileStream Open(string relative, FileAccess access)
        {
            return new FileStream(Path.Combine(GameDir, relative), FileMode.Open, access,
                access == FileAccess.Read ? FileShare.Read : FileShare.None);
        }

        private static long Align(long n)
        {
            return (n + 31) / 32 * 32;
        }

        private void EnsureGameClosed(Manifest m)
        {
            EnsureClosed(Path.Combine(GameDir, GameExe.FileName), "Gorky 17");
            if (m.OpenGorky != null) EnsureClosed(m.OpenGorky.Path, "OpenGorky");
        }

        private static void EnsureClosed(string exe, string name)
        {
            exe = Path.GetFullPath(exe);
            foreach (Process p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
            {
                string running = null;
                try { running = p.MainModule.FileName; }
                catch (Exception) { }   // cannot inspect it: assume it is this game
                if (running == null || string.Equals(running, exe, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Close " + name + " first.");
            }
        }
    }
}
