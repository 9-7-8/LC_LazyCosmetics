using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace LazyCosmetics
{
    /// <summary>One cosmetic found inside a .cosmetics file.</summary>
    internal class Entry
    {
        public string Id;
        public int Slot;          // MoreCompany's CosmeticType
        public string Asset;      // the prefab's name inside the bundle
        public int IconFormat;    // UnityEngine.TextureFormat, 0 = no icon
        public int IconWidth, IconHeight;
        public byte[] Icon;       // raw texture data: only for an icon just made, until the list is saved
        public string IconFile;   // otherwise the icon stays on disk: the list file that holds it,
        public long IconAt;       // where it starts in that file
        public int IconLength;    // and its size
    }

    /// <summary>What one .cosmetics file held when it was last read. Size and last-write time say whether it changed.</summary>
    internal class FileRecord
    {
        public string Path;       // relative to the plugins folder
        public long Size, Ticks;
        public ulong Print;       // Fingerprint: the same on every install of the same file (Ticks isn't)
        public List<Entry> Entries = new List<Entry>();
    }

    /// <summary>Reads icons back from the list files that hold them. Open it for one batch of icons and dispose it
    /// before the list is written again: it keeps each file it read from open.</summary>
    internal sealed class IconReader : IDisposable
    {
        readonly Dictionary<string, FileStream> files = new Dictionary<string, FileStream>(StringComparer.Ordinal);
        readonly Dictionary<int, byte[]> buffers = new Dictionary<int, byte[]>();

        /// <summary>The icon's raw texture data, or null if the cosmetic has none. The array is used again by the
        /// next call for an icon of the same size, so use it before then.</summary>
        internal byte[] Read(Entry e)
        {
            if (e.Icon != null) return e.Icon;
            if (e.IconFile == null || e.IconLength <= 0) return null;
            if (!files.TryGetValue(e.IconFile, out var file))
                files[e.IconFile] = file = new FileStream(e.IconFile, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024);
            if (!buffers.TryGetValue(e.IconLength, out var data)) buffers[e.IconLength] = data = new byte[e.IconLength];
            file.Seek(e.IconAt, SeekOrigin.Begin);
            for (int got = 0, n; got < data.Length; got += n)
                if ((n = file.Read(data, got, data.Length - got)) <= 0) throw new EndOfStreamException();
            return data;
        }

        public void Dispose()
        {
            foreach (var file in files.Values) file.Dispose();
            files.Clear();
        }
    }

    /// <summary>The list on disk: BepInEx/cache/LazyCosmetics/cosmetics.bin. Read once at launch; written only when a
    /// .cosmetics file was new, changed or gone. A list that is damaged, from another version, or made with another
    /// icon size is ignored (everything is read again). Icons are not read with the list: each entry only notes where
    /// its icon is (<see cref="IconReader"/> fetches it when it's shown).</summary>
    internal static class CosmeticList
    {
        const string Magic = "LAZYCOSMETICS";
        const int FormatVersion = 2;

        internal static string FilePath => System.IO.Path.Combine(BepInEx.Paths.CachePath, "LazyCosmetics", "cosmetics.bin");

        /// <summary>A ready-made list shipped with a modpack (in config/, which modpack exports carry): BepInEx/config/LazyCosmetics/cosmetics.bin.
        /// Its files are matched by path, size and fingerprint, so it works on any install and only changed files are opened.</summary>
        internal static string ReadyMadePath => System.IO.Path.Combine(BepInEx.Paths.ConfigPath, "LazyCosmetics", "cosmetics.bin");

        /// <summary>A quick fingerprint of a file: FNV-1a over its size and its first and last 64 KB (a few ms per file).</summary>
        internal static ulong Fingerprint(string path)
        {
            const int Chunk = 64 * 1024;
            const ulong FnvOffset = 14695981039346656037UL, FnvPrime = 1099511628211UL;   // 64-bit FNV-1a
            ulong h = FnvOffset;
            void Mix(byte[] b, int n) { for (int i = 0; i < n; i++) { h ^= b[i]; h *= FnvPrime; } }
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, Chunk))
            {
                long len = fs.Length;
                Mix(BitConverter.GetBytes(len), sizeof(long));
                var buf = new byte[Chunk];
                int n = fs.Read(buf, 0, (int)Math.Min(Chunk, len));
                Mix(buf, n);
                if (len > Chunk)
                {
                    fs.Seek(Math.Max(Chunk, len - Chunk), SeekOrigin.Begin);
                    n = fs.Read(buf, 0, Chunk);
                    Mix(buf, n);
                }
            }
            return h;
        }

        internal static Dictionary<string, FileRecord> Read(int iconSize) => Read(FilePath, iconSize);

        internal static Dictionary<string, FileRecord> Read(string file, int iconSize)
        {
            var result = new Dictionary<string, FileRecord>(StringComparer.Ordinal);
            if (!File.Exists(file)) return result;
            try
            {
                using (var stream = File.OpenRead(file))
                using (var r = new BinaryReader(stream, Encoding.UTF8))
                {
                    if (r.ReadString() != Magic || r.ReadInt32() != FormatVersion || r.ReadInt32() != iconSize) return result;
                    int files = r.ReadInt32();
                    for (int i = 0; i < files; i++)
                    {
                        var f = new FileRecord { Path = r.ReadString(), Size = r.ReadInt64(), Ticks = r.ReadInt64(), Print = r.ReadUInt64() };
                        int n = r.ReadInt32();
                        for (int j = 0; j < n; j++)
                        {
                            var e = new Entry { Id = r.ReadString(), Slot = r.ReadInt32(), Asset = r.ReadString(), IconFormat = r.ReadInt32(), IconWidth = r.ReadInt32(), IconHeight = r.ReadInt32() };
                            int len = r.ReadInt32();
                            if (len > 0)
                            {
                                e.IconFile = file; e.IconAt = stream.Position; e.IconLength = len;
                                if (stream.Seek(len, SeekOrigin.Current) > stream.Length) throw new EndOfStreamException();
                            }
                            f.Entries.Add(e);
                        }
                        result[f.Path] = f;
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"The list of cosmetics in {file} couldn't be read, so it isn't used: " + e.Message);
                result.Clear();
            }
            return result;
        }

        /// <summary>Writes the list. Icons that are only on disk are copied across from the list file that holds them
        /// (the old list or the ready-made one). Afterwards every entry's icon is in the new file and none in memory.</summary>
        internal static void Write(int iconSize, IEnumerable<FileRecord> records)
        {
            string path = FilePath, temp = path + ".tmp";
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            var placed = new List<(Entry entry, long at, int length)>();
            using (var icons = new IconReader())
            using (var stream = File.Create(temp))
            using (var w = new BinaryWriter(stream, Encoding.UTF8))
            {
                var list = new List<FileRecord>(records);
                w.Write(Magic); w.Write(FormatVersion); w.Write(iconSize); w.Write(list.Count);
                foreach (var f in list)
                {
                    w.Write(f.Path); w.Write(f.Size); w.Write(f.Ticks); w.Write(f.Print); w.Write(f.Entries.Count);
                    foreach (var e in f.Entries)
                    {
                        w.Write(e.Id); w.Write(e.Slot); w.Write(e.Asset); w.Write(e.IconFormat); w.Write(e.IconWidth); w.Write(e.IconHeight);
                        var icon = icons.Read(e);
                        w.Write(icon?.Length ?? 0);
                        if (icon == null) continue;
                        w.Flush();
                        placed.Add((e, stream.Position, icon.Length));
                        w.Write(icon);
                    }
                }
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
            foreach (var (entry, at, length) in placed)
            {
                entry.Icon = null; entry.IconFile = path; entry.IconAt = at; entry.IconLength = length;
            }
        }

        internal static void Delete()
        {
            try { if (File.Exists(FilePath)) File.Delete(FilePath); }
            catch { }   // a list that stays behind is only read again; it is checked against the files every launch
        }
    }
}
