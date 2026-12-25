namespace LazyCosmetics
{
    /// <summary>For other mods. These names won't change.
    ///
    /// With Lazy Cosmetics, MoreCompany's <c>CosmeticRegistry.cosmeticInstances</c> holds an empty stand-in for each
    /// cosmetic (right id and slot, no model) until something puts it on through <c>CosmeticApplication.ApplyCosmetic</c>.
    /// A mod that copies <c>cosmeticInstances[id].gameObject</c> itself should call <see cref="EnsureLoaded"/> first.
    /// Since 0.2.2 a cosmetic's <c>icon</c> is one shared blank texture (the real icons are only made for MoreCompany's
    /// menu while it is open); a mod that shows icons somewhere else gets one from <see cref="CreateIcon"/>.
    ///
    /// Call from Unity's main thread. As a soft dependency, find this class through the plugin's own assembly
    /// (<c>Chainloader.PluginInfos["nine78.lazycosmetics"].Instance.GetType().Assembly.GetType("LazyCosmetics.Api")</c>)
    /// or reference the DLL and keep the calls in a <c>NoInlining</c> method.</summary>
    public static class Api
    {
        /// <summary>Loads the real model of this cosmetic into MoreCompany's registry if only its stand-in is there.
        /// True: <c>cosmeticInstances[cosmeticId]</c> may be used (it's the real one, or not a cosmetic this mod handles).
        /// False: it couldn't be loaded and is now treated as not installed (removed from the registry).
        /// Cheap when it's already loaded. A model loaded this way may be let go again after a full scene change
        /// (menu to ship, ship to menu) or when the ship is back in orbit, if nobody wears it; call this again before
        /// each new copy.</summary>
        public static bool EnsureLoaded(string cosmeticId) => Lazy.EnsureLoaded(cosmeticId);

        /// <summary>True if MoreCompany's registry holds the real model for this id right now (loaded by this mod or by
        /// MoreCompany itself). False if the id is unknown or only its stand-in is there.</summary>
        public static bool IsLoaded(string cosmeticId) => Lazy.IsLoaded(cosmeticId);

        /// <summary>A new texture with this cosmetic's small icon (the "Icon size" setting, compressed, not readable),
        /// read from the list on disk. The caller owns it: <c>Destroy</c> it when it's no longer shown. Null if the id
        /// isn't a cosmetic this mod handles or it has no icon. (0.2.2)</summary>
        public static UnityEngine.Texture2D CreateIcon(string cosmeticId) => Lazy.CreateIcon(cosmeticId);
    }
}
