using System;
using System.Collections.Generic;
using System.IO;

namespace Lord2Shared
{
    // Stage and verify before publishing. All moves stay on one volume. A
    // failed move rolls back the files already moved, including new files.
    // This is exception recovery, not a power-loss journal.
    internal sealed class FileBatch : IDisposable
    {
        // Only publish these top-level directories. In particular, never publish
        // the transcoder's temporary work tree or a nested directory from media.
        static readonly string[] PublishedFolders = { "", "cd_data", "patch", "tools" };
        readonly string target, work, saved;
        readonly FileStream gate;
        readonly List<string> remove = new List<string>();
        bool retain, committed;
        public string Stage { get; private set; }

        public static void CheckLeaf(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                name != name.Trim() || name.EndsWith(".") || name != Path.GetFileName(name))
                throw new InvalidDataException("Unexpected file name: " + name);
        }

        public static void CheckPlain(string path)
        {
            if ((File.Exists(path) || Directory.Exists(path)) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Linked file or directory cannot be replaced: " + path);
        }

        // Skip identical files, including a running local launcher. Stop reading
        // at the first difference instead of scanning an entire video or track.
        public static bool SameContents(string left, string right)
        {
            using (var a = File.OpenRead(left))
            using (var b = File.OpenRead(right))
            {
                long remaining = a.Length;
                if (remaining != b.Length) return false;
                int capacity = (int)Math.Min(remaining, 65536);
                var x = new byte[capacity];
                var y = new byte[capacity];
                while (remaining > 0)
                {
                    int size = (int)Math.Min(remaining, capacity);
                    ReadBlock(a, x, size);
                    ReadBlock(b, y, size);
                    int i = 0;
                    for (; i <= size - 8; i += 8)
                        if (BitConverter.ToInt64(x, i) != BitConverter.ToInt64(y, i)) return false;
                    for (; i < size; ++i)
                        if (x[i] != y[i]) return false;
                    remaining -= size;
                }
                return true;
            }
        }

        static void ReadBlock(Stream file, byte[] block, int size)
        {
            for (int offset = 0; offset < size; )
            {
                int count = file.Read(block, offset, size - offset);
                if (count == 0) throw new EndOfStreamException();
                offset += count;
            }
        }

        public FileBatch(string destination)
        {
            if (string.IsNullOrWhiteSpace(destination)) throw new ArgumentException("Missing destination.");
            target = Path.GetFullPath(destination).TrimEnd('\\', '/');
            if (target.Length < 3 || target == Path.GetPathRoot(destination))
                throw new ArgumentException("Choose a game directory.");
            Directory.CreateDirectory(target);
            CheckPlain(target);
            CheckPlain(Path.Combine(target, "cd_data"));
            work = Path.Combine(target, ".lord2-" + Guid.NewGuid().ToString("N"));
            Stage = Path.Combine(work, "new");
            saved = Path.Combine(work, "old");
            gate = new FileStream(Path.Combine(target, ".lord2-install.lock"), FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 1, FileOptions.DeleteOnClose);
            try
            {
                Directory.CreateDirectory(Stage);
                Directory.CreateDirectory(saved);
            }
            catch { Dispose(); throw; }
        }

        // A deletion is a same-volume move kept until all changes succeed.
        public void Remove(string name)
        {
            CheckLeaf(name);
            remove.Add(name);
        }

        public void Commit()
        {
            if (committed) throw new InvalidOperationException("Already committed.");
            var files = new SortedDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            foreach (string name in remove) files.Add(name, false);
            var newFolders = new List<string>();
            foreach (string folder in PublishedFolders)
            {
                string dir = Path.Combine(Stage, folder);
                if (!Directory.Exists(dir)) continue;
                CheckPlain(dir);
                string destination = Path.Combine(target, folder);
                CheckPlain(destination);
                if (File.Exists(destination)) throw new IOException("Directory name occupied by a file: " + destination);
                if (!Directory.Exists(destination)) newFolders.Add(destination);
                foreach (string path in Directory.GetFiles(dir))
                {
                    CheckPlain(path);
                    string name = Path.GetFileName(path);
                    CheckLeaf(name);
                    files.Add(Path.Combine(folder, name), true);
                }
            }
            var changed = new List<string>();
            try
            {
                foreach (var pair in files)
                {
                    string rel = pair.Key;
                    string dst = Path.Combine(target, rel);
                    string backup = Path.Combine(saved, rel);
                    CheckPlain(dst);
                    if (Directory.Exists(dst)) throw new IOException("File name occupied by a directory: " + dst);
                    if (File.Exists(dst))
                    {
                        if (pair.Value && SameContents(dst, Path.Combine(Stage, rel))) continue;
                        Directory.CreateDirectory(Path.GetDirectoryName(backup));
                        File.Move(dst, backup);
                    }
                    changed.Add(rel);
                    if (pair.Value)
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(dst));
                        File.Move(Path.Combine(Stage, rel), dst);
                    }
                }
                committed = true;
            }
            catch (Exception failure)
            {
                var errors = new List<Exception> { failure };
                for (int i = changed.Count - 1; i >= 0; i--)
                {
                    string rel = changed[i], dst = Path.Combine(target, rel), backup = Path.Combine(saved, rel);
                    try
                    {
                        if (files[rel] && !File.Exists(Path.Combine(Stage, rel)) && File.Exists(dst))
                            File.Move(dst, Path.Combine(Stage, rel));
                        if (File.Exists(backup)) File.Move(backup, dst);
                    }
                    catch (Exception ex) { errors.Add(ex); }
                }
                foreach (string folder in newFolders)
                {
                    try { if (Directory.Exists(folder)) Directory.Delete(folder, false); }
                    catch (IOException) { } // Leave unrelated files intact.
                    catch (UnauthorizedAccessException) { }
                }
                if (errors.Count > 1)
                {
                    retain = true;
                    throw new AggregateException("Rollback incomplete. Keep the recovery directory: " + work, errors);
                }
                throw;
            }
        }

        // Private work folders may also contain an extracted cabinet or a
        // conversion scratch directory. Check each directory before descending.
        static void PrepareCleanup(DirectoryInfo folder)
        {
            CheckPlain(folder.FullName);
            foreach (var item in folder.EnumerateFileSystemInfos())
            {
                if ((item.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Linked item in private working directory: " + item.FullName);
                var child = item as DirectoryInfo;
                if (child != null) PrepareCleanup(child);
                else if ((item.Attributes & FileAttributes.ReadOnly) != 0)
                    item.Attributes &= ~FileAttributes.ReadOnly;
            }
        }

        public void Dispose()
        {
            try
            {
                if (!retain && Directory.Exists(work))
                {
                    // Only the private, generated working directory can be discarded.
                    PrepareCleanup(new DirectoryInfo(work));
                    Directory.Delete(work, true);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            finally { if (gate != null) gate.Dispose(); }
        }
    }
}
