using System;
using System.Collections;
using System.Collections.Generic;
using MoreCompany.Cosmetics;
using UnityEngine;
using UnityEngine.UI;

namespace LazyCosmetics
{
    /// <summary>The icons in MoreCompany's cosmetics menu, made only while the menu is on screen. MoreCompany builds one
    /// button per cosmetic when the main menu or the pause menu is set up, long before anyone opens the cosmetics
    /// screen, and gives each button its cosmetic's <c>icon</c>: for this mod's cosmetics that is one shared blank
    /// texture. This component sits on the list of buttons. When the list comes on screen it reads the small icons from
    /// the list on disk, a few each frame from the top; when the list is hidden it destroys them again.</summary>
    internal class MenuIcons : MonoBehaviour
    {
        const string ButtonsPath = "CosmeticsScreen/CosmeticsHolder/Content";
        const int PerFrame = 64;

        readonly List<(RawImage image, Entry entry)> buttons = new List<(RawImage, Entry)>();
        readonly List<Texture2D> made = new List<Texture2D>();
        static bool logged;

        /// <summary>Call right after MoreCompany's PopulateCosmetics has rebuilt the buttons.</summary>
        internal static void Attach()
        {
            if (Lazy.IconsKept) return;
            try
            {
                var gui = CosmeticRegistry.cosmeticGUIGlobalScale;
                var content = gui != null ? gui.Find(ButtonsPath) : null;
                if (content == null) return;
                var icons = content.GetComponent<MenuIcons>();
                if (icons == null) icons = content.gameObject.AddComponent<MenuIcons>();
                if (icons.Watch(content)) return;
                Plugin.Log.LogWarning("MoreCompany's cosmetics menu isn't laid out as expected, so every icon is kept loaded instead.");
            }
            catch (Exception e) { Plugin.Log.LogWarning("Couldn't set up the cosmetics menu's icons, so every icon is kept loaded instead: " + e.Message); }
            Lazy.KeepIcons();
            CosmeticRegistry.PopulateCosmetics();   // again, now that each cosmetic carries its own icon
        }

        /// <summary>Notes which button shows which cosmetic. MoreCompany has just added one button per registry entry,
        /// in the registry's order, after the old buttons (those are destroyed at the end of the frame).</summary>
        bool Watch(Transform content)
        {
            Release();
            buttons.Clear();
            var registry = CosmeticRegistry.cosmeticInstances;
            int child = content.childCount - registry.Count;
            if (child < 0) return false;
            foreach (var cosmetic in registry)
            {
                var icon = content.GetChild(child++).Find("Icon");
                var image = icon != null ? icon.GetComponent<RawImage>() : null;
                if (image == null || image.texture != cosmetic.Value.icon) { buttons.Clear(); return false; }
                var entry = Lazy.EntryOf(cosmetic.Key);
                if (entry != null) buttons.Add((image, entry));
            }
            if (isActiveAndEnabled) StartCoroutine(Fill());
            return true;
        }

        void OnEnable()
        {
            if (buttons.Count > 0) StartCoroutine(Fill());
        }

        void OnDisable() => Release();

        IEnumerator Fill()
        {
            for (int next = 0; next < buttons.Count; next += PerFrame)
            {
                if (!FillFrom(next)) yield break;
                yield return null;
            }
            if (logged) yield break;
            logged = true;
            Plugin.Log.LogInfo($"Cosmetics menu opened: {made.Count} icons read from the list, {PerFrame} a frame; they are freed when it closes.");
        }

        /// <summary>The next few icons. The list file is only open for the length of this call.</summary>
        bool FillFrom(int first)
        {
            try
            {
                using (var icons = new IconReader())
                    for (int i = first; i < buttons.Count && i < first + PerFrame; i++)
                    {
                        var (image, entry) = buttons[i];
                        if (image == null) continue;
                        var tex = Lazy.MakeIcon(entry, icons);
                        if (tex == null) continue;
                        made.Add(tex);
                        image.texture = tex;
                    }
                return true;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Couldn't read the cosmetics' icons from the list (the menu shows empty squares): " + e.Message);
                return false;
            }
        }

        void Release()
        {
            StopAllCoroutines();
            if (made.Count == 0) return;
            foreach (var (image, _) in buttons) if (image != null) image.texture = Lazy.Blank;
            foreach (var tex in made) Destroy(tex);
            made.Clear();
        }
    }
}
