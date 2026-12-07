using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using HarmonyLib;
using Mono.Cecil;

namespace LazyCosProbePatcher
{
    /// <summary>Test tool (never shipped): times the Awake of MoreCompany and Lazy Cosmetics, and when BepInEx finished
    /// loading plugins. Results go into AppDomain data "lzc.times" for the probe to print.</summary>
    public static class TimePatcher
    {
        public static IEnumerable<string> TargetDLLs { get; } = new string[0];
        public static void Patch(AssemblyDefinition _) { }
        static readonly Harmony harmony = new Harmony("lzc.probe.times");
        static readonly Dictionary<string, Stopwatch> clocks = new Dictionary<string, Stopwatch>();

        public static void Initialize()
        {
            AppDomain.CurrentDomain.AssemblyLoad += (s, a) =>
            {
                try
                {
                    var n = a.LoadedAssembly.GetName().Name;
                    string type = n == "MoreCompany" ? "MoreCompany.MainClass" : n == "LazyCosmetics" ? "LazyCosmetics.Plugin" : null;
                    if (type == null) return;
                    var m = a.LoadedAssembly.GetType(type).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                    harmony.Patch(m, prefix: new HarmonyMethod(typeof(TimePatcher), nameof(Before)), postfix: new HarmonyMethod(typeof(TimePatcher), nameof(After)));
                }
                catch { }
            };
            // (never patch Chainloader.Start here: that loads UnityEngine before Unity is ready and breaks the game)
        }

        static void Before(object __instance) => clocks[__instance.GetType().FullName] = Stopwatch.StartNew();
        static void After(object __instance)
        {
            if (clocks.TryGetValue(__instance.GetType().FullName, out var c)) Add($"{__instance.GetType().Assembly.GetName().Name} Awake took {c.ElapsedMilliseconds} ms");
        }
        static void Add(string s) => AppDomain.CurrentDomain.SetData("lzc.times", (AppDomain.CurrentDomain.GetData("lzc.times") as string ?? "") + s + "\n");
    }
}
