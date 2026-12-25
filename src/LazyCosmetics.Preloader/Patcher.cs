using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Mono.Cecil;

namespace LazyCosmetics.Preloader
{
    /// <summary>The preloader part of Lazy Cosmetics. MoreCompany opens every .cosmetics file under plugins in its own
    /// Awake (MainClass.RecursiveCosmeticLoad), before any plugin that depends on it can run. So this part waits for
    /// MoreCompany.dll to load and puts a Harmony prefix on that one method: the scan is skipped and remembered, and the
    /// Lazy Cosmetics plugin (which loads right after MoreCompany) registers cheap stand-ins instead.
    /// Safety: if the plugin DLL isn't installed, nothing is patched. If the plugin never takes over (it failed to load,
    /// for example), MoreCompany's own scan runs as soon as BepInEx has loaded every plugin, so no cosmetic goes missing.
    /// It changes no game code on disk.</summary>
    public static class Patcher
    {
        public static IEnumerable<string> TargetDLLs { get; } = new string[0];
        public static void Patch(AssemblyDefinition _) { }

        // Shared with the plugin through AppDomain data, so neither DLL has to reference the other.
        const string Skipped = "LazyCosmetics.Skipped";   // object[] { MoreCompany's MainClass, the folder it was asked to scan }
        const string Bypass = "LazyCosmetics.Bypass";     // true: let MoreCompany's scan run (the plugin's fallback)
        const string Handled = "LazyCosmetics.Handled";   // true: the plugin took over

        static readonly ManualLogSource Log = Logger.CreateLogSource("LazyCosmetics.Preloader");
        static Harmony harmony;
        static bool patched;

        const string PluginDll = "LazyCosmetics.dll";
        const string MoreCompanyAssembly = "MoreCompany", MoreCompanyMain = "MoreCompany.MainClass";

        /// <summary>MoreCompany's RecursiveCosmeticLoad(string) on its main class, or null if this version has none.</summary>
        static MethodInfo FindScan(Type main) =>
            main?.GetMethod("RecursiveCosmeticLoad", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new[] { typeof(string) }, null);

        public static void Initialize()
        {
            try
            {
                if (!PluginInstalled()) { Log.LogInfo("LazyCosmetics.dll isn't in the plugins folder: MoreCompany loads cosmetics as usual."); return; }
                // Nothing that touches Unity may happen here: the preloader runs before Unity is ready (patching
                // BepInEx's Chainloader here, for example, loads UnityEngine too early and breaks the game).
                harmony = new Harmony("nine78.lazycosmetics.preloader");
                AppDomain.CurrentDomain.AssemblyLoad += OnAssemblyLoad;
            }
            catch (Exception e) { Log.LogWarning("Not taking part, MoreCompany loads cosmetics as usual: " + e.Message); }
        }

        static bool PluginInstalled()
        {
            try { return Directory.GetFiles(Paths.PluginPath, PluginDll, SearchOption.AllDirectories).Length > 0; }
            catch { return false; }   // plugins folder can't be listed: stay out of the way
        }

        static void OnAssemblyLoad(object sender, AssemblyLoadEventArgs args)
        {
            if (patched) return;
            string name;
            try { name = args.LoadedAssembly.GetName().Name; }
            catch { return; }   // an assembly with no readable name isn't MoreCompany
            if (name != MoreCompanyAssembly) return;
            patched = true;
            try
            {
                var scan = FindScan(args.LoadedAssembly.GetType(MoreCompanyMain, false));
                if (scan == null) { Log.LogWarning("This MoreCompany has no RecursiveCosmeticLoad(string): leaving it alone."); return; }
                harmony.Patch(scan, prefix: new HarmonyMethod(typeof(Patcher), nameof(BeforeScan)));
            }
            catch (Exception e) { Log.LogWarning("Couldn't patch MoreCompany, it loads cosmetics as usual: " + e.Message); }
        }

        /// <summary>MoreCompany calls this once for the plugins folder and then once per subfolder. The first call is
        /// skipped (so the subfolders are never reached) and remembered for the plugin.</summary>
        static bool BeforeScan(object __instance, string directory)
        {
            try
            {
                var domain = AppDomain.CurrentDomain;
                if (domain.GetData(Bypass) is bool b && b) return true;
                if (domain.GetData(Skipped) != null) return true;
                domain.SetData(Skipped, new object[] { __instance, directory });
                SafetyNet.Arm();
                Log.LogInfo("Skipped MoreCompany's scan of every .cosmetics file; Lazy Cosmetics takes over.");
                return false;
            }
            catch { return true; }   // anything wrong here: MoreCompany scans as usual
        }

        /// <summary>The safety net: if the scan was skipped but the plugin never took over, run it now.</summary>
        internal static void AfterAllPlugins()
        {
            try
            {
                var domain = AppDomain.CurrentDomain;
                if (!(domain.GetData(Skipped) is object[] skipped) || domain.GetData(Handled) is bool h && h) return;
                Log.LogWarning("The Lazy Cosmetics plugin didn't load: MoreCompany loads every cosmetic now, as it normally would.");
                domain.SetData(Bypass, true);
                domain.SetData(Handled, true);
                var scan = FindScan(skipped[0].GetType());
                scan.Invoke(skipped[0], new[] { skipped[1] });
            }
            catch (Exception e) { Log.LogError("MoreCompany's own cosmetic scan failed: " + e); }
        }
    }

    /// <summary>Runs <see cref="Patcher.AfterAllPlugins"/> on the first frame. BepInEx loads every plugin in one go before
    /// that, so by then the Lazy Cosmetics plugin has either taken over or isn't coming. Created only from inside
    /// MoreCompany's Awake, when Unity is ready.</summary>
    internal class SafetyNet : UnityEngine.MonoBehaviour
    {
        internal static void Arm()
        {
            var go = new UnityEngine.GameObject("LazyCosmetics safety net") { hideFlags = UnityEngine.HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<SafetyNet>();
        }

        void Start()
        {
            Patcher.AfterAllPlugins();
            Destroy(gameObject);
        }
    }
}
