using System;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace LazyCosmetics
{
    /// <summary>Lazy Cosmetics: MoreCompany sees a cheap stand-in (id, body slot, small icon) for every cosmetic, read
    /// from a list on disk; the real model is loaded the first time MoreCompany's CosmeticApplication.ApplyCosmetic asks
    /// for it. The preloader part (LazyCosmetics.Preloader) has already stopped MoreCompany's own scan by the time this
    /// runs; if anything here goes wrong, that scan is run after all, so cosmetics never go missing.</summary>
    [BepInPlugin(Guid, Name, Version)]
    [BepInDependency("me.swipez.melonloader.morecompany")]
    [BepInDependency(LethalConfigSupport.Guid, BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "nine78.lazycosmetics", Name = "Lazy Cosmetics", Version = "0.2.2";

        internal static ManualLogSource Log;
        internal static ConfigEntry<bool> Enabled, UnloadBrowsed, LazyIcons, Rebuild;
        internal static ConfigEntry<int> IconSize;

        void Awake()
        {
            Log = Logger;
            Enabled = Config.Bind("General", "Load cosmetics when worn", true,
                "On: MoreCompany's cosmetics load the first time someone wears or previews one, not all at launch. Faster start, much less memory with big cosmetic packs. Off: MoreCompany loads every cosmetic at launch, as it normally does.");
            UnloadBrowsed = Config.Bind("General", "Forget cosmetics only looked at", true,
                "On: cosmetics nobody wears any more (you only tried them on in the menu, or the player wearing them left) are let go when the game changes scene (menu to ship, ship to menu) and each time the ship is back in orbit, so they don't keep using memory.");
            LazyIcons = Config.Bind("General", "Load icons when the menu opens", true,
                "On: the icons in MoreCompany's cosmetics menu are read from disk while that menu is on screen and freed when it closes (about 16 KB of memory per cosmetic the rest of the time, 38 MB with 2,400 cosmetics). Off: every icon is loaded at launch and kept, as before 0.2.2; turn it off if another mod's cosmetics menu shows empty icons.");
            IconSize = Config.Bind("Cache", "Icon size", 128, new ConfigDescription(
                "Size in pixels of the cosmetic icons kept on disk and shown in MoreCompany's cosmetics menu. Bigger is sharper and uses more memory. Changing it rebuilds the list of cosmetics on the next launch (one slow start).",
                new AcceptableValueRange<int>(32, 512)));
            Rebuild = Config.Bind("Cache", "Rebuild list on next launch", false,
                "On: forget the saved list of cosmetics and read every .cosmetics file again on the next launch (one slow start), then this turns itself off. Only needed if something looks wrong.");
            LethalConfigSupport.TryRegister(Config, "Loads MoreCompany cosmetics only when someone wears them: faster launch and far less memory with big cosmetic packs.", Log,
                "General/Forget cosmetics only looked at");

            var domain = AppDomain.CurrentDomain;
            if (!(domain.GetData("LazyCosmetics.Skipped") is object[] skipped))
            {
                Log.LogWarning("The preloader part (BepInEx/patchers) isn't installed or didn't run, so MoreCompany loaded every cosmetic itself. Reinstall the mod to fix it.");
                return;
            }
            domain.SetData("LazyCosmetics.Handled", true);
            object moreCompany = skipped[0];
            string folder = (string)skipped[1];

            if (!Enabled.Value) { Log.LogInfo("Turned off in the settings: MoreCompany loads every cosmetic as usual."); RunMoreCompanyScan(moreCompany, folder); return; }
            try
            {
                new Harmony(Guid).PatchAll(typeof(Patches));
                Lazy.Start(folder);
            }
            catch (Exception e)
            {
                Log.LogError("Something went wrong, so MoreCompany loads every cosmetic as usual: " + e);
                Lazy.Abandon();
                RunMoreCompanyScan(moreCompany, folder);
            }
        }

        /// <summary>MoreCompany's own scan of every .cosmetics file, exactly as it would have run.</summary>
        internal static void RunMoreCompanyScan(object moreCompany, string folder)
        {
            AppDomain.CurrentDomain.SetData("LazyCosmetics.Bypass", true);
            var scan = moreCompany.GetType().GetMethod("RecursiveCosmeticLoad", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new[] { typeof(string) }, null);
            scan.Invoke(moreCompany, new object[] { folder });
        }
    }

    [HarmonyPatch]
    internal static class Patches
    {
        /// <summary>Every cosmetic MoreCompany puts on anything (menu preview, players, dead bodies, Masked, and other mods
        /// such as LethalEmotesAPI and Crew Expendable) goes through here: load the real one first if needed.</summary>
        [HarmonyPatch(typeof(MoreCompany.Cosmetics.CosmeticApplication), nameof(MoreCompany.Cosmetics.CosmeticApplication.ApplyCosmetic))]
        [HarmonyPrefix]
        static bool BeforeApply(string cosmeticId, ref bool __result)
        {
            if (Lazy.EnsureLoaded(cosmeticId)) return true;
            __result = false;   // couldn't be loaded: treated as not installed
            return false;
        }

        /// <summary>MoreCompany has just rebuilt its menu's buttons (main menu, pause menu, or another mod asked).
        /// First, so that a mod that sorts the buttons afterwards finds them already matched to their cosmetics.</summary>
        [HarmonyPatch(typeof(MoreCompany.Cosmetics.CosmeticRegistry), nameof(MoreCompany.Cosmetics.CosmeticRegistry.PopulateCosmetics))]
        [HarmonyPostfix, HarmonyPriority(Priority.First)]
        static void AfterPopulate() => MenuIcons.Attach();
    }
}
