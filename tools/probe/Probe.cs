using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using BepInEx;
using GameNetcodeStuff;
using MoreCompany;
using MoreCompany.Cosmetics;
using Unity.Netcode;
using UnityEngine;

namespace LazyCosProbe
{
    /// <summary>Test tool for Lazy Cosmetics (never shipped). Only with --lzc-probe on the command line.
    /// Measures launch time and memory, and checks that cosmetics really show (have meshes) on the menu's preview figure,
    /// on other players, on dead bodies and on a Masked. Writes BepInEx/lzc-probe.txt.
    ///   --lzc-solo: drives a whole run by itself: menu, open the cosmetics screen, try on 10 cosmetics, host a LAN game on a
    ///     throwaway save, land, spawn a Masked copying the local player, die, then quit.
    ///   otherwise (a two-copy LAN run driven by the Modpack Builder smoke test): only watches and records, and on the host
    ///     spawns a Masked copying the other player once landed.
    ///   --lzc-floor=MB: quit if the PC's free commit drops below this (default 2000).
    ///   --lzc-maxtime=S: give up this many seconds after the process started (default 600 solo, 1500 watching).</summary>
    [BepInPlugin("lzc.probe", "Lazy Cosmetics probe", "1.0.0")]
    [BepInDependency("me.swipez.melonloader.morecompany")]
    public class Probe : BaseUnityPlugin
    {
        static readonly string[] Args = Environment.GetCommandLineArgs();
        static bool Solo => Args.Contains("--lzc-solo");
        static bool LanHost => Args.Contains("--mb-lan-host");
        static double MaxTime => Args.Where(a => a.StartsWith("--lzc-maxtime=")).Select(a => double.Parse(a.Substring(14), CultureInfo.InvariantCulture)).DefaultIfEmpty(Solo ? 600 : 1500).First();
        static double Floor => Args.Where(a => a.StartsWith("--lzc-floor=")).Select(a => double.Parse(a.Substring(12), CultureInfo.InvariantCulture)).DefaultIfEmpty(2000).First();
        static readonly StringBuilder notes = new StringBuilder();
        static string OutFile => Path.Combine(Paths.BepInExRootPath, "lzc-probe.txt");
        static volatile bool stop, lowMemory;
        static double peakCommit, lowestFree = double.MaxValue;

        void Awake()
        {
            if (!Args.Contains("--lzc-probe")) return;
            File.WriteAllText(OutFile, "RUNNING\n");
            new Thread(Sample) { IsBackground = true }.Start();
            var go = new GameObject("LazyCosProbe") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<Driver>();
            Line($"probe awake at {Since():0.0} s after the process started");
        }

        static double Since() => (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalSeconds;
        static string F(double v) => v.ToString("0", CultureInfo.InvariantCulture);

        static void Line(string s)
        {
            lock (notes) { notes.AppendLine(s); try { File.WriteAllText(OutFile, "RUNNING\n" + notes); } catch { } }
        }

        static void Sample()
        {
            while (!stop)
            {
                var m = Mem(); double free = FreeCommit();
                peakCommit = Math.Max(peakCommit, m.commit); lowestFree = Math.Min(lowestFree, free);
                if (free < Floor) lowMemory = true;
                if (free < Floor * 0.6) { Line($"KILLED: the PC was down to {F(free)} MB free commit"); Process.GetCurrentProcess().Kill(); }
                Thread.Sleep(250);
            }
        }

        static void Mark(string what)
        {
            var m = Mem();
            int bundles = AssetBundle.GetAllLoadedAssetBundles().Count();
            Line($"MARK {Since(),6:0.0} s  {what,-28} commit {F(m.commit)} MB | working set {F(m.ws)} MB | Unity allocated {F(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / MB)} MB | textures {F(Texture.currentTextureMemory / MB)} MB | bundles open {bundles} | {RegistryState()}");
        }

        static string RegistryState()
        {
            var all = CosmeticRegistry.cosmeticInstances;
            int withModel = all.Values.Count(c => c != null && c.GetComponentsInChildren<Renderer>(true).Length > 0);
            return $"cosmetics listed {all.Count}, with a model in memory {withModel}";
        }

        /// <summary>"3 cosmetics: id (model, 2 renderers, active), ..."</summary>
        static string Describe(CosmeticApplication app, out int shown, out int total)
        {
            shown = 0; total = 0;
            if (app == null) return "no CosmeticApplication";
            var parts = new List<string>();
            foreach (var c in app.spawnedCosmetics)
            {
                if (c == null) continue;
                total++;
                var rs = c.GetComponentsInChildren<Renderer>(true);
                bool meshes = rs.Length > 0 && rs.All(r => r is SkinnedMeshRenderer sk ? sk.sharedMesh != null : !(r is MeshRenderer) || (r.GetComponent<MeshFilter>()?.sharedMesh != null));
                if (meshes) shown++;
                parts.Add($"{c.cosmeticId} ({(meshes ? "model" : "NO MODEL")}, {rs.Length} renderers, {(c.gameObject.activeSelf ? "on" : "off")})");
            }
            return $"{total} cosmetics: " + string.Join(", ", parts);
        }

        static void Check(string what, CosmeticApplication app, int expected)
        {
            string d = Describe(app, out int shown, out int total);
            bool pass = total >= expected && shown == total && total > 0;
            Line($"{(pass ? "PASS" : "FAIL")} {what}: {d}");
        }

        internal class Driver : MonoBehaviour
        {
            bool quitting;
            readonly HashSet<int> bodiesSeen = new HashSet<int>();

            void Start() => StartCoroutine(Solo ? SoloRun() : Watch());

            void Update()
            {
                if (lowMemory && !quitting) Finish("STOPPED: low memory");
                if (Since() > MaxTime && !quitting) Finish("GAVE UP (time)");
            }

            IEnumerator ReachMenu()
            {
                PreInitSceneScript pre = null;
                for (float t = 0; t < 300 && pre == null; t += 0.25f) { pre = FindObjectOfType<PreInitSceneScript>(); yield return new WaitForSecondsRealtime(0.25f); }
                if (Solo && pre != null) pre.ChooseLaunchOption(false);
                for (float t = 0; t < 300; t += 0.25f)
                {
                    var menu = FindObjectOfType<MenuManager>();
                    if (menu != null && !menu.isInitScene) break;
                    yield return new WaitForSecondsRealtime(0.25f);
                }
                Line($"main menu reached at {Since():0.0} s after the process started");
                Line(((AppDomain.CurrentDomain.GetData("lzc.times") as string) ?? "(no plugin times: tools/probe-patcher missing)").TrimEnd());
            }

            IEnumerator SoloRun()
            {
                Application.runInBackground = true;
                yield return ReachMenu();
                yield return new WaitForSecondsRealtime(15f);
                Mark("main menu, settled");

                // open the cosmetics screen: the preview figure puts on the saved selection
                var screen = CosmeticRegistry.cosmeticGUIGlobalScale != null ? CosmeticRegistry.cosmeticGUIGlobalScale.Find("CosmeticsScreen") : null;
                if (screen == null) { Line("FAIL no cosmetics screen in the menu"); Finish("INCOMPLETE"); yield break; }
                var clock = Stopwatch.StartNew();
                screen.gameObject.SetActive(true);
                Line($"opened the cosmetics screen in {clock.ElapsedMilliseconds} ms");
                yield return new WaitForSecondsRealtime(3f);
                var selected = CosmeticRegistry.locallySelectedCosmetics.Where(CosmeticRegistry.cosmeticInstances.ContainsKey).ToList();
                Check("menu preview wears the saved selection (" + string.Join(", ", selected) + ")", CosmeticRegistry.displayGuyCosmeticApplication, selected.Count);
                Mark("cosmetics screen open");

                // try on 10 cosmetics from the big pack, one at a time, as a player clicking would
                var browse = CosmeticRegistry.cosmeticInstances.Keys.Where(k => k.StartsWith("sluka", StringComparison.OrdinalIgnoreCase) && !selected.Contains(k)).Take(10).ToList();
                var times = new List<string>();
                foreach (var id in browse)
                {
                    clock.Restart();
                    CosmeticRegistry.ToggleCosmetic(id);
                    CosmeticRegistry.UpdateCosmeticsOnDisplayGuy(true);
                    long ms = clock.ElapsedMilliseconds;
                    bool on = CosmeticRegistry.displayGuyCosmeticApplication.spawnedCosmeticsIds.Contains(id);
                    var inst = CosmeticRegistry.displayGuyCosmeticApplication.spawnedCosmetics.FirstOrDefault(c => c != null && c.cosmeticId == id);
                    bool model = inst != null && inst.GetComponentsInChildren<Renderer>(true).Length > 0;
                    times.Add($"{id} {ms} ms{(on && model ? "" : " NOT SHOWN")}");
                    yield return new WaitForSecondsRealtime(0.5f);
                    CosmeticRegistry.ToggleCosmetic(id);
                    CosmeticRegistry.UpdateCosmeticsOnDisplayGuy(true);
                    yield return new WaitForSecondsRealtime(0.3f);
                }
                bool allShown = times.All(t => !t.Contains("NOT SHOWN"));
                Line($"{(allShown && browse.Count > 0 ? "PASS" : "FAIL")} tried on {browse.Count} cosmetics: " + string.Join("; ", times));
                screen.gameObject.SetActive(false);
                yield return new WaitForSecondsRealtime(3f);
                Mark("menu after trying on 10");

                // host a LAN game on a throwaway save
                DeleteTestSave();
                var gnm = GameNetworkManager.Instance;
                gnm.currentSaveFileName = SaveName;
                gnm.lobbyHostSettings = new HostSettings("Lazy cosmetics test", false);
                gnm.StartHost();
                for (float t = 0; t < 120; t += 0.5f)
                {
                    var s = StartOfRound.Instance;
                    if (s != null && s.localPlayerController != null && s.inShipPhase && TimeOfDay.Instance != null) break;
                    yield return new WaitForSecondsRealtime(0.5f);
                }
                var sor = StartOfRound.Instance;
                if (sor == null || sor.localPlayerController == null) { Line("FAIL never got into the ship"); Finish("INCOMPLETE"); yield break; }
                yield return new WaitForSecondsRealtime(15f);
                sor.allowLocalPlayerDeath = false;
                Mark("in orbit");
                int me = (int)sor.localPlayerController.playerClientId;
                Line("MoreCompany's list for the local player: " + (MainClass.playerIdsAndCosmetics.TryGetValue(me, out var mine) ? string.Join(", ", mine) : "(none)"));
                Check("local player wears the selection (hidden to themself)", sor.localPlayerController.transform.Find("ScavengerModel/metarig")?.GetComponent<CosmeticApplication>(), selected.Count);

                sor.StartGameServerRpc();
                for (float t = 0; t < 150 && !(sor.shipHasLanded && RoundManager.Instance.dungeonCompletedGenerating); t += 1f) yield return new WaitForSecondsRealtime(1f);
                if (!sor.shipHasLanded) { Line("FAIL never landed"); Finish("INCOMPLETE"); yield break; }
                yield return new WaitForSecondsRealtime(10f);
                Mark("landed on " + sor.currentLevel.PlanetName);

                yield return MaskedTest(sor.localPlayerController, selected.Count);
                yield return new WaitForSecondsRealtime(2f);

                sor.allowLocalPlayerDeath = true;
                sor.localPlayerController.KillPlayer(Vector3.zero);
                yield return new WaitForSecondsRealtime(3f);
                var body = sor.localPlayerController.deadBody;
                Check("dead body wears the selection", body != null ? body.GetComponent<CosmeticApplication>() : null, selected.Count);
                Mark("after the body and Masked");
                Finish("DONE");
            }

            /// <summary>LAN runs: record at the same moments on both sides; the smoke test drives the game.</summary>
            IEnumerator Watch()
            {
                yield return ReachMenu();
                yield return new WaitForSecondsRealtime(3f);
                Mark("main menu");
                StartOfRound sor = null;
                while ((sor = StartOfRound.Instance) == null || sor.localPlayerController == null) yield return new WaitForSecondsRealtime(1f);
                // wait for the other player
                for (float t = 0; t < 300 && sor.allPlayerScripts.Count(p => p.isPlayerControlled) < 2; t += 1f) yield return new WaitForSecondsRealtime(1f);
                yield return new WaitForSecondsRealtime(10f);
                Mark("in orbit, both players");
                CheckOthers(sor, "in orbit");
                while (!sor.shipHasLanded) yield return WatchBodies(sor);
                yield return new WaitForSecondsRealtime(8f);
                Mark("landed");
                CheckOthers(sor, "on the moon");
                if (LanHost)
                {
                    var other = sor.allPlayerScripts.FirstOrDefault(p => p.isPlayerControlled && p != sor.localPlayerController);
                    if (other != null) yield return MaskedTest(other, 1);
                }
                for (float t = 0; t < 600 && !quitting; t += 1f) yield return WatchBodies(sor);
            }

            IEnumerator WatchBodies(StartOfRound sor)
            {
                foreach (var p in sor.allPlayerScripts)
                {
                    if (p == null || p.deadBody == null || bodiesSeen.Contains(p.deadBody.GetInstanceID())) continue;
                    bodiesSeen.Add(p.deadBody.GetInstanceID());
                    var body = p.deadBody;
                    yield return new WaitForSecondsRealtime(2f);
                    if (body == null) continue;
                    var list = MainClass.playerIdsAndCosmetics.TryGetValue((int)p.playerClientId, out var l) ? l : new List<string>();
                    Check($"dead body of player {p.playerClientId} wears their {list.Count} cosmetics", body.GetComponent<CosmeticApplication>(), list.Count);
                    Mark("after a death");
                }
                yield return new WaitForSecondsRealtime(1f);
            }

            static void CheckOthers(StartOfRound sor, string when)
            {
                foreach (var p in sor.allPlayerScripts.Where(p => p.isPlayerControlled && p != sor.localPlayerController))
                {
                    var list = MainClass.playerIdsAndCosmetics.TryGetValue((int)p.playerClientId, out var l) ? l : new List<string>();
                    Check($"{when}: other player {p.playerClientId} shows their {list.Count} cosmetics ({string.Join(", ", list)})",
                        p.transform.Find("ScavengerModel/metarig")?.GetComponent<CosmeticApplication>(), Math.Max(1, list.Count));
                }
            }

            IEnumerator MaskedTest(PlayerControllerB copy, int expected)
            {
                EnemyType masked = StartOfRound.Instance.levels.SelectMany(l => l.Enemies.Concat(l.OutsideEnemies).Concat(l.DaytimeEnemies))
                    .Select(e => e.enemyType).FirstOrDefault(t => t != null && t.enemyName == "Masked");
                if (masked == null) { Line("FAIL no Masked enemy type found"); yield break; }
                var nodes = RoundManager.Instance.outsideAINodes;
                Vector3 at = nodes != null && nodes.Length > 0 ? nodes[nodes.Length - 1].transform.position : copy.transform.position + Vector3.forward * 40f;
                var reference = RoundManager.Instance.SpawnEnemyGameObject(at, 0f, -1, masked);
                yield return new WaitForSecondsRealtime(0.5f);
                if (!reference.TryGet(out NetworkObject no)) { Line("FAIL the Masked didn't spawn"); yield break; }
                var m = no.GetComponent<MaskedPlayerEnemy>();
                m.mimickingPlayer = copy;
                m.SetEnemyOutside(true);
                yield return new WaitForSecondsRealtime(2f);
                Check($"Masked copying player {copy.playerClientId}", m.transform.Find("ScavengerModel/metarig")?.GetComponent<CosmeticApplication>(), expected);
                if (no != null && no.IsSpawned) no.Despawn(true);
            }

            const string SaveName = "LazyCosTest";
            static void DeleteTestSave()
            {
                foreach (var name in new[] { SaveName, SaveName + ".moddata" })
                    try { var f = Path.Combine(Application.persistentDataPath, name); if (File.Exists(f)) File.Delete(f); } catch { }
            }

            void Finish(string how)
            {
                if (quitting) return;
                quitting = true;
                Mark("end");
                stop = true;
                lock (notes) File.WriteAllText(OutFile, $"{how}\npeak commit {F(peakCommit)} MB | lowest free commit on the PC {F(lowestFree)} MB\n{notes}");
                if (Solo) { DeleteTestSave(); Application.quitting += DeleteTestSave; Application.Quit(); }
            }

            void OnApplicationQuit()
            {
                if (quitting) return;
                quitting = true; stop = true;
                lock (notes) File.WriteAllText(OutFile, $"ENDED (game closed)\npeak commit {F(peakCommit)} MB | lowest free commit on the PC {F(lowestFree)} MB\n{notes}");
            }
        }

        // ---------------- Windows' own numbers (same as LazyMoons' probe) ----------------
        [StructLayout(LayoutKind.Sequential)]
        struct Counters { public uint cb, faults; public UIntPtr peakWs, ws, a, b, c, d, pagefile, peakPagefile, priv; }
        [StructLayout(LayoutKind.Sequential)]
        struct Status { public uint len, load; public ulong totalPhys, availPhys, totalPage, availPage, totalVirt, availVirt, ext; }
        [DllImport("psapi.dll")] static extern bool GetProcessMemoryInfo(IntPtr h, out Counters c, uint size);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Status s);
        const double MB = 1048576.0;
        static (double commit, double ws) Mem()
        {
            if (!GetProcessMemoryInfo(GetCurrentProcess(), out var c, (uint)Marshal.SizeOf(typeof(Counters)))) return (-1, -1);
            return (c.priv.ToUInt64() / MB, c.ws.ToUInt64() / MB);
        }
        static double FreeCommit()
        {
            var s = new Status { len = (uint)Marshal.SizeOf(typeof(Status)) };
            return GlobalMemoryStatusEx(ref s) ? s.availPage / MB : double.MaxValue;
        }
    }
}
