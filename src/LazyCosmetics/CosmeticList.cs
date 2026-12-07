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
        public byte[] Icon;       // raw texture data
    }

    /// <summary>What one .cosmetics file held when it was last read. Size and last-write time say whether it changed.</summary>
    internal class FileRecord
    {
        public string Path;       // relative to the plugins folder
        public long Size, Ticks;
        public List<Entry> Entries = new List<Entry>();
    }

    /// <summary>The list on disk: BepInEx/cache/LazyCosmetics/cosmetics.bin. Read once at launch; written only when a
    /// .cosmetics file was new, changed or gone. A list that is damaged, from another version, or made with another
    /// icon size is ignored (everything is read again).</summary>
    internal static class CosmeticList
    {
        const string Magic = "LAZYCOSMETICS";
        const int FormatVersion = 1;

        internal static string FilePath => System.IO.Path.Combine(BepInEx.Paths.CachePath, "LazyCosmetics", "cosmetics.bin");

        internal static Dictionary<string, FileRecord> Read(int iconSize)
        {
            var result = new Dictionary<string, FileRecord>(StringComparer.Ordinal);
            if (!File.Exists(FilePath)) return result;
            try
            {
                using (var r = new BinaryReader(File.OpenRead(FilePath), Encoding.UTF8))
                {
                    if (r.ReadString() != Magic || r.ReadInt32() != FormatVersion || r.ReadInt32() != iconSize) return result;
                    int files = r.ReadInt32();
                    for (int i = 0; i < files; i++)
                    {
                        var f = new FileRecord { Path = r.ReadString(), Size = r.ReadInt64(), Ticks = r.ReadInt64() };
                        int n = r.ReadInt32();
                        for (int j = 0; j < n; j++)
                        {
                            var e = new Entry { Id = r.ReadString(), Slot = r.ReadInt32(), Asset = r.ReadString(), IconFormat = r.ReadInt32(), IconWidth = r.ReadInt32(), IconHeight = r.ReadInt32() };
                            int len = r.ReadInt32();
                            e.Icon = len > 0 ? r.ReadBytes(len) : null;
                            if (len > 0 && e.Icon.Length != len) throw new EndOfStreamException();
                            f.Entries.Add(e);
                        }
                        result[f.Path] = f;
                    }
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("The saved list of cosmetics couldn't be read, so every .cosmetics file is read again: " + e.Message);
                result.Clear();
            }
            return result;
        }

        internal static void Write(int iconSize, IEnumerable<FileRecord> records)
        {
            string path = FilePath, temp = path + ".tmp";
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            using (var w = new BinaryWriter(File.Create(temp), Encoding.UTF8))
            {
                var list = new List<FileRecord>(records);
                w.Write(Magic); w.Write(FormatVersion); w.Write(iconSize); w.Write(list.Count);
                foreach (var f in list)
                {
                    w.Write(f.Path); w.Write(f.Size); w.Write(f.Ticks); w.Write(f.Entries.Count);
                    foreach (var e in f.Entries)
                    {
                        w.Write(e.Id); w.Write(e.Slot); w.Write(e.Asset); w.Write(e.IconFormat); w.Write(e.IconWidth); w.Write(e.IconHeight);
                        w.Write(e.Icon?.Length ?? 0);
                        if (e.Icon != null) w.Write(e.Icon);
                    }
                }
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path);
        }

        internal static void Delete()
        {
            try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch { }
        }
    }
}
