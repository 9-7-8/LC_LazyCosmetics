using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using MoreCompany;
using MoreCompany.Cosmetics;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LazyCosmetics
{
    /// <summary>The stand-ins and the loading on first use.</summary>
    internal static class Lazy
    {
        /// <summary>One cosmetic MoreCompany knows only as a stand-in until it's needed.</summary>
        class Slot
        {
            public string File;              // full path of its .cosmetics file
            public string RelFile;           // the same, relative to the plugins folder (its key in the list)
            public string Asset;             // the prefab's name in that file
            public CosmeticInstance StandIn; // what MoreCompany sees until then
            public CosmeticInstance Real;    // the loaded prefab, while it's loaded
            public bool Failed;
        }

        static readonly Dictionary<string, Slot> slots = new Dictionary<string, Slot>(StringComparer.Ordinal);
        static readonly HashSet<string> loaded = new HashSet<string>(StringComparer.Ordinal);
        static Dictionary<string, FileRecord> records;
        static int iconSize;

        static Dictionary<string, CosmeticInstance> Registry => CosmeticRegistry.cosmeticInstances;

        // ------------------------------------------------------------------ launch

        internal static void Start(string folder)
        {
            var clock = Stopwatch.StartNew();
            iconSize = Math.Max(32, Math.Min(512, Plugin.IconSize.Value)) / 4 * 4;   // block-compressed icons need a multiple of 4
            if (Plugin.Rebuild.Value) { CosmeticList.Delete(); Plugin.Rebuild.Value = false; Plugin.Log.LogInfo("Rebuilding the list of cosmetics, as asked."); }

            // Phase 1: work out what every file holds, from the list or by reading new and changed files. Nothing is
            // registered yet, so if this fails MoreCompany can still do everything itself.
            var old = CosmeticList.Read(iconSize);
            var readyMade = CosmeticList.Read(CosmeticList.ReadyMadePath, iconSize);
            var files = new List<string>();
            FindFiles(folder, files);
            records = new Dictionary<string, FileRecord>(StringComparer.Ordinal);
            var plan = new List<(string path, FileRecord record)>();
            int read = 0, unreadable = 0, matched = 0;
            var toRead = new List<(string path, string rel, FileInfo info, int index)>();
            foreach (var path in files)
            {
                string rel = Relative(folder, path);
                var info = new FileInfo(path);
                if (old.TryGetValue(rel, out var rec) && rec.Size == info.Length && rec.Ticks == info.LastWriteTimeUtc.Ticks)
                {
                    records[rel] = rec; plan.Add((path, rec)); continue;
                }
                // not in this install's list (first launch, or the file's date changed): a list with the same file, by fingerprint
                FileRecord same = null;
                ulong print = 0;
                if ((readyMade.TryGetValue(rel, out var rm) && rm.Size == info.Length) || (rec != null && rec.Size == info.Length))
                {
                    try { print = CosmeticList.Fingerprint(path); } catch { print = 0; }
                    if (print != 0 && rm != null && rm.Size == info.Length && rm.Print == print) same = rm;
                    else if (print != 0 && rec != null && rec.Size == info.Length && rec.Print == print) same = rec;
                }
                if (same != null)
                {
                    same.Ticks = info.LastWriteTimeUtc.Ticks; matched++;
                    records[rel] = same; plan.Add((path, same)); continue;
                }
                plan.Add((path, null));
                toRead.Add((path, rel, info, plan.Count - 1));
            }
            if (toRead.Count > 0)
                Plugin.Log.LogInfo($"Reading {toRead.Count} new or changed .cosmetics files once (of {files.Count}); later launches skip this." +
                    (readyMade.Count == 0 && old.Count == 0 ? " No ready-made list was found in config/LazyCosmetics." : ""));
            for (int i = 0; i < toRead.Count; i++)
            {
                var (path, rel, info, index) = toRead[i];
                var rec = ReadFile(path, rel, info);
                if ((i + 1) % 100 == 0 || i + 1 == toRead.Count)
                    Plugin.Log.LogInfo($"Reading cosmetics: {i + 1} of {toRead.Count} files ({clock.Elapsed.TotalSeconds:0} s).");
                if (rec == null) { unreadable++; continue; }
                read++;
                records[rel] = rec; plan[index] = (path, rec);
            }
            bool changed = read > 0 || matched > 0 || old.Count != records.Count || old.Keys.Any(k => !records.ContainsKey(k));
            if (changed)
            {
                try { CosmeticList.Write(iconSize, records.Values); }
                catch (Exception e) { Plugin.Log.LogWarning("Couldn't save the list of cosmetics (it will be read again next launch): " + e.Message); }
            }

            // Phase 2: register, in MoreCompany's own order, with its own rules for disabled and duplicate ids.
            var disabled = new HashSet<string>(MainClass.disabledCosmetics.Value.Split(','));
            int standIns = 0, normal = 0;
            foreach (var (path, rec) in plan)
            {
                if (rec == null) { LoadNormally(path); normal++; continue; }
                foreach (var e in rec.Entries)
                {
                    if (disabled.Contains(e.Id)) { Plugin.Log.LogInfo($"Skipped cosmetic: {e.Id}, bundle: {path}, reason: disabled"); continue; }
                    if (Registry.ContainsKey(e.Id)) { Plugin.Log.LogWarning($"Skipped cosmetic: {e.Id}, bundle: {path}, reason: duplicate id"); continue; }
                    var standIn = MakeStandIn(e);
                    slots[e.Id] = new Slot { File = path, RelFile = rec.Path, Asset = e.Asset, StandIn = standIn };
                    Registry.Add(e.Id, standIn);
                    standIns++;
                }
            }
            SceneManager.sceneLoaded += OnSceneLoaded;
            Plugin.Log.LogInfo($"{files.Count} .cosmetics files: {standIns} cosmetics wait to be worn ({read} new or changed files read, {matched} matched from a list by fingerprint" +
                (unreadable > 0 ? $", {normal} loaded the usual way" : "") + $") in {clock.ElapsedMilliseconds} ms.");
        }

        /// <summary>Undoes Start, so MoreCompany's own scan can run instead.</summary>
        internal static void Abandon()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            foreach (var kv in slots)
                if (Registry.TryGetValue(kv.Key, out var c) && c == kv.Value.StandIn) Registry.Remove(kv.Key);
            slots.Clear();
        }

        /// <summary>Same order as MoreCompany's RecursiveCosmeticLoad: subfolders first, then this folder's files.</summary>
        static void FindFiles(string dir, List<string> into)
        {
            foreach (var sub in Directory.GetDirectories(dir)) FindFiles(sub, into);
            foreach (var file in Directory.GetFiles(dir)) if (file.EndsWith(".cosmetics")) into.Add(file);
        }

        static string Relative(string folder, string path) =>
            path.StartsWith(folder, StringComparison.OrdinalIgnoreCase) ? path.Substring(folder.Length).TrimStart('\\', '/').Replace('\\', '/') : path.Replace('\\', '/');

        /// <summary>Opens a new or changed file once to learn its cosmetics and keep small icons, then unloads all of it.</summary>
        static FileRecord ReadFile(string path, string rel, FileInfo info)
        {
            AssetBundle bundle = null;
            try
            {
                bundle = AssetBundle.LoadFromFile(path);
                if (bundle == null) throw new Exception("not a bundle Unity can open");
                var rec = new FileRecord { Path = rel, Size = info.Length, Ticks = info.LastWriteTimeUtc.Ticks, Print = CosmeticList.Fingerprint(path) };
                foreach (var name in bundle.GetAllAssetNames())
                {
                    if (!name.EndsWith(".prefab")) continue;
                    var go = bundle.LoadAsset<GameObject>(name);
                    var ci = go != null ? go.GetComponent<CosmeticInstance>() : null;
                    if (ci == null) continue;
                    var e = new Entry { Id = ci.cosmeticId, Slot = (int)ci.cosmeticType, Asset = name };
                    Shrink(ci.icon, e);
                    rec.Entries.Add(e);
                }
                return rec;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Couldn't read {rel} ({e.Message}): MoreCompany loads it the usual way.");
                return null;
            }
            finally { if (bundle != null) bundle.Unload(true); }
        }

        /// <summary>A small copy of the icon, compressed the way the game's own textures are.</summary>
        static void Shrink(Texture2D icon, Entry e)
        {
            if (icon == null) return;
            var rt = RenderTexture.GetTemporary(iconSize, iconSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var before = RenderTexture.active;
            Texture2D small = null;
            try
            {
                Graphics.Blit(icon, rt);
                RenderTexture.active = rt;
                small = new Texture2D(iconSize, iconSize, TextureFormat.RGBA32, false, false);
                small.ReadPixels(new Rect(0, 0, iconSize, iconSize), 0, 0, false);
                small.Apply(false);
                small.Compress(true);
                e.Icon = small.GetRawTextureData();
                e.IconFormat = (int)small.format; e.IconWidth = small.width; e.IconHeight = small.height;
            }
            finally
            {
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(rt);
                if (small != null) Object.Destroy(small);
            }
        }

        static CosmeticInstance MakeStandIn(Entry e)
        {
            var go = new GameObject("LazyCosmetics stand-in " + e.Id);
            go.SetActive(false);
            Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            var ci = go.AddComponent<CosmeticInstance>();
            ci.cosmeticId = e.Id;
            ci.cosmeticType = (CosmeticType)e.Slot;
            if (e.Icon != null)
            {
                try
                {
                    var tex = new Texture2D(e.IconWidth, e.IconHeight, (TextureFormat)e.IconFormat, false, false) { name = "LazyCosmetics icon " + e.Id };
                    tex.LoadRawTextureData(e.Icon);
                    tex.Apply(false, true);   // keeps no copy in normal memory
                    tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    ci.icon = tex;
                }
                catch (Exception x) { Plugin.Log.LogDebug($"No icon for {e.Id}: {x.Message}"); }
            }
            return ci;
        }

        /// <summary>MoreCompany's own handling of one file, for a file this mod couldn't read.</summary>
        static void LoadNormally(string path)
        {
            var bundle = AssetBundle.LoadFromFile(path);
            if (bundle == null) return;
            CosmeticRegistry.LoadCosmeticsFromBundle(bundle, path);
            bundle.Unload(false);
        }

        // ------------------------------------------------------------------ first use

        /// <summary>True if the registry holds a real cosmetic for this id (not one of our stand-ins).</summary>
        internal static bool IsLoaded(string id)
        {
            if (id == null || !Registry.TryGetValue(id, out var current) || current == null) return false;
            return !(slots.TryGetValue(id, out var s) && current == s.StandIn);
        }

        /// <summary>True if MoreCompany may go on with this id (the real cosmetic is in place, or it isn't one of ours).</summary>
        internal static bool EnsureLoaded(string id)
        {
            try
            {
                if (id == null || !slots.TryGetValue(id, out var s)) return true;
                if (s.Failed) return false;
                if (!Registry.TryGetValue(id, out var current) || current != s.StandIn) return true;
                var clock = Stopwatch.StartNew();
                AssetBundle bundle = null;
                try
                {
                    bundle = AssetBundle.LoadFromFile(s.File);
                    if (bundle == null) throw new Exception("the file couldn't be opened");
                    var go = bundle.LoadAsset<GameObject>(s.Asset);
                    var real = go != null ? go.GetComponent<CosmeticInstance>() : null;
                    if (real == null || real.cosmeticId != id) throw new Exception("it's no longer in that file");
                    go.hideFlags = HideFlags.DontUnloadUnusedAsset;   // what MoreCompany does with the ones it loads
                    if (s.StandIn.icon != null) real.icon = s.StandIn.icon;   // the small icon; the big one can then be freed
                    s.Real = real;
                    Registry[id] = real;
                    loaded.Add(id);
                    Plugin.Log.LogInfo($"Loaded {id} on first use ({clock.ElapsedMilliseconds} ms).");
                    return true;
                }
                finally { if (bundle != null) bundle.Unload(false); }
            }
            catch (Exception e)
            {
                if (slots.TryGetValue(id, out var s))
                {
                    s.Failed = true;
                    if (Registry.TryGetValue(id, out var c) && c == s.StandIn) Registry.Remove(id);
                    Forget(s.RelFile);
                }
                Plugin.Log.LogWarning($"Couldn't load cosmetic {id} ({e.Message}); it's treated as not installed. Its file is read again next launch.");
                return false;
            }
        }

        static void Forget(string relFile)
        {
            try { if (records != null && records.Remove(relFile)) CosmeticList.Write(iconSize, records.Values); }
            catch { CosmeticList.Delete(); }
        }

        // ------------------------------------------------------------------ letting go

        /// <summary>After a full scene change (menu to ship, ship to menu), lets go of cosmetics that were only looked at:
        /// not selected, not in anyone's list, and with no copy left anywhere. Unity frees them once nothing refers to them;
        /// if some other mod still holds one, it simply stays.</summary>
        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single || loaded.Count == 0 || !Plugin.UnloadBrowsed.Value) return;
            try
            {
                var keep = new HashSet<string>(CosmeticRegistry.locallySelectedCosmetics, StringComparer.Ordinal);
                foreach (var list in MainClass.playerIdsAndCosmetics.Values) if (list != null) keep.UnionWith(list);
                foreach (var ci in Object.FindObjectsByType<CosmeticInstance>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (ci != null && ci.cosmeticId != null && !(slots.TryGetValue(ci.cosmeticId, out var s) && ci == s.StandIn)) keep.Add(ci.cosmeticId);

                var letGo = loaded.Where(id => !keep.Contains(id)).ToList();
                foreach (var id in letGo)
                {
                    var s = slots[id];
                    if (Registry.TryGetValue(id, out var c) && c == s.Real) Registry[id] = s.StandIn;
                    if (s.Real != null) s.Real.gameObject.hideFlags = HideFlags.None;
                    s.Real = null;
                    loaded.Remove(id);
                }
                if (letGo.Count > 0)
                {
                    Resources.UnloadUnusedAssets();
                    Plugin.Log.LogInfo($"Let go of {letGo.Count} cosmetics only looked at; {loaded.Count} still loaded.");
                }
            }
            catch (Exception e) { Plugin.Log.LogWarning("Couldn't let go of browsed cosmetics (they just stay loaded): " + e.Message); }
        }
    }
}
