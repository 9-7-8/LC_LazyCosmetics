# Lazy Cosmetics: developer notes

How the mod works, what it patches, its public API, how to build it and how it is tested. The player page is [README.md](README.md); the store page is [release/README.md](release/README.md); full test results are in [TESTING.md](TESTING.md).

## 1. What it does

- **At launch:** MoreCompany's scan of every `.cosmetics` file under `BepInEx/plugins` is skipped. Instead, Lazy Cosmetics reads its list (`BepInEx/cache/LazyCosmetics/cosmetics.bin`) and registers one hidden stand-in per cosmetic in MoreCompany's own registry (`CosmeticRegistry.cosmeticInstances`), in MoreCompany's order and with MoreCompany's rules for disabled and duplicate ids. MoreCompany's built-in cosmetics (inside its DLL) load as usual.
- **The list:** each `.cosmetics` file is recorded by its path under `plugins`, size, last-write time and a fingerprint (FNV-1a of its size and its first and last 64 KB), with every cosmetic in it (id, body slot, prefab name) and a small icon (128 px, DXT-compressed). The list is read as a stream: the icons stay in the file, and each entry only notes where its icon is. A file that's new or changed is opened once at launch to fill this in, then fully unloaded. So the first launch after adding or updating cosmetic packs takes about as long as without the mod; every later launch skips the work.
- **Ready-made list:** a modpack can ship the list in `BepInEx/config/LazyCosmetics/cosmetics.bin` (modpack exports carry `config/`). A file whose date doesn't match is looked up there (and in the install's own list) by path, size and fingerprint, so the list works on any install: only files that really differ are opened. While files are read, a progress line is logged every 100 files.
- **On first use:** the first time anything asks MoreCompany to put a cosmetic on (`CosmeticApplication.ApplyCosmetic`), only that cosmetic's prefab is loaded from its file, swapped into the registry, and MoreCompany carries on as normal. Every cosmetic path goes through that one method: the menu's preview figure, your own player, other players (when their list arrives), late joiners, dead bodies, Masked, LethalEmotesAPI's emote model and Crew Expendable's dead crews.
- **Menu icons:** MoreCompany builds one button per cosmetic when the main menu or the pause menu is set up, and every button shows its cosmetic's `icon`. For this mod's cosmetics that is one shared blank 4 px texture; the real small icons are read from the list only while the cosmetics list is on screen (64 a frame, from the top) and destroyed when it's hidden. With 2,412 cosmetics that is about 38 MB of icon textures that are not made at launch and kept (computed: 16 KB per 128 px DXT5 icon), plus the same again in managed memory for the bytes they would be made from. Not measured in the game yet.
- **Letting go:** cosmetics nobody wears any more are let go on the next full scene change (menu to ship, ship to menu) and each time a moon is unloaded (the ship is back in orbit), if nobody wears them (not in your selection, not in any player's list, no copy left anywhere). Unity then frees them once nothing refers to them; if another mod still holds one, it stays.
- **Sync is untouched.** MoreCompany syncs cosmetics by id strings; the stand-ins carry the same ids, so players with and without this mod see each other's cosmetics as before. Nothing extra is sent over the network.

**Settings** (`BepInEx/config/nine78.lazycosmetics.cfg`, all shown in LethalConfig with their descriptions):

| Section | Setting | Default | What it does |
|---|---|---|---|
| General | Load cosmetics when worn | on | The mod's main switch. Off: MoreCompany loads every cosmetic at launch as normal (needs a restart). |
| General | Forget cosmetics only looked at | on | Let go of cosmetics nobody wears any more at the next scene change and each time the ship is back in orbit. Takes effect at once. |
| General | Load icons when the menu opens | on | Menu icons are read from disk while MoreCompany's cosmetics menu is on screen and freed when it closes. Off: every icon is loaded at launch and kept (needs a restart). |
| Cache | Icon size | 128 (32-512) | Size of the cached icons shown in MoreCompany's cosmetics menu. Changing it rebuilds the list once (needs a restart). |
| Cache | Rebuild list on next launch | off | Forget the list and read every file again next launch, then turns itself off. |

## 2. How it works

### Architecture

Two DLLs, because MoreCompany scans in its own `Awake`, before any plugin that depends on it can run:

| File / class | Job |
|---|---|
| `src/LazyCosmetics.Preloader/Patcher.cs` (`LazyCosmetics.Preloader.Patcher`, ships as `BepInEx/patchers/LazyCosmetics/LazyCosmetics.Preloader.dll`) | A BepInEx preloader patcher with no target DLLs (it rewrites no assembly). If `LazyCosmetics.dll` is in `plugins`, it listens for `AppDomain.AssemblyLoad`; when MoreCompany.dll loads it puts a Harmony prefix on `MoreCompany.MainClass.RecursiveCosmeticLoad(string)` that skips the first call and remembers the MoreCompany instance and folder (AppDomain data `LazyCosmetics.Skipped`). It touches nothing in Unity during the preloader stage. |
| `SafetyNet` (same file) | A hidden object made when the scan is skipped. On the first frame (after BepInEx has loaded every plugin) it checks the plugin took over (`LazyCosmetics.Handled`); if not, it runs MoreCompany's scan itself, so cosmetics never go missing. |
| `src/LazyCosmetics/Plugin.cs` (`LazyCosmetics.Plugin`, GUID `nine78.lazycosmetics`, hard dependency on MoreCompany so it runs right after it) | Settings and LethalConfig; takes over (`LazyCosmetics.Handled`); patches `ApplyCosmetic`; starts `Lazy`. If the setting is off, or anything throws, it undoes what it did and runs MoreCompany's own scan (`RecursiveCosmeticLoad` with `LazyCosmetics.Bypass` set). |
| `src/LazyCosmetics/Lazy.cs` (`LazyCosmetics.Lazy`) | Reads/updates the list, makes the stand-ins, loads on first use, lets go of browsed cosmetics. |
| `src/LazyCosmetics/CosmeticList.cs` | The list file: a binary file with a format version and the icon size; a damaged list or one from another version or icon size is ignored (everything is read again). Read as a stream that skips the icons; `IconReader` fetches single icons by their position in the file. Written through a temporary file, copying across the icons that are only on disk. |
| `src/LazyCosmetics/MenuIcons.cs` (`LazyCosmetics.MenuIcons`) | A component on the menu's list of buttons (`CosmeticsScreen/CosmeticsHolder/Content`): makes the icons in `OnEnable`, destroys them in `OnDisable`. |
| `src/LazyCosmetics/LethalConfigSupport.cs` | LethalConfig support (soft dependency), the same helper as Crew Expendable's. |

### Launch (in order)

1. Find every `.cosmetics` file in MoreCompany's order (subfolders first, then the folder's files; `file.EndsWith(".cosmetics")`).
2. For each, look it up in the list by relative path + size + `LastWriteTimeUtc` ticks. If that misses, compute its fingerprint and look it up in the ready-made list (`config/LazyCosmetics/cosmetics.bin`, only read when some file misses) and the install's own list by path + size + fingerprint; a match is used as is (its date updated). Otherwise it's new or changed: `AssetBundle.LoadFromFile`, load each `.prefab` that has a `CosmeticInstance`, note id/slot/prefab name, copy the icon through a `RenderTexture` into a small `Texture2D`, `Compress` it and keep the raw data; then `Unload(true)`. A file that can't be read this way is loaded the MoreCompany way (`CosmeticRegistry.LoadCosmeticsFromBundle`, `Unload(false)`).
3. Save the list if anything changed.
4. Register: skip ids in MoreCompany's "Disabled Cosmetics" setting and ids already registered (MoreCompany's own log lines), otherwise add a stand-in: an inactive `GameObject` (`HideAndDontSave`, `DontDestroyOnLoad`) with a `CosmeticInstance` holding the id, slot and the shared blank icon. With "Load icons when the menu opens" off, every stand-in then gets its own icon texture (`LoadRawTextureData`, no CPU copy kept), read back from the list file.

### The menu's icons

A postfix on `CosmeticRegistry.PopulateCosmetics` (priority `First`, so a mod that sorts the buttons in its own postfix finds them already matched) pairs the buttons MoreCompany just made with the registry's entries: MoreCompany adds one button per entry, in the registry's order, after the old buttons, which it destroys at the end of the frame. So the last `cosmeticInstances.Count` children of `Content` are the new buttons, in order. Each pair is checked (the button's `Icon` `RawImage` must show that entry's `icon`); if the count or any pair is off, the mod logs a warning, gives every cosmetic its own icon for the rest of the session (as with "Load icons when the menu opens" off) and has MoreCompany build the buttons again. `MenuIcons.OnEnable` starts a coroutine that reads 64 icons a frame (the list file is opened and closed each frame, so it is never held open), `OnDisable` puts the blank texture back and destroys the icons. Suit Tailor's Suits tab hides the list, which frees the icons too.

### First use

`ApplyCosmetic(id)` prefix: if the registry still holds this id's stand-in, open its file, `LoadAsset<GameObject>` only that prefab, check its `CosmeticInstance` id, mark it `DontUnloadUnusedAsset` (as MoreCompany does), give it the stand-in's icon (the shared blank one, so the prefab's own big icon can be freed), put it in the registry, `Unload(false)`. MoreCompany's method then instantiates it as usual. The time is logged (`Loaded <id> on first use (N ms)`). If the file is gone or the id isn't in it any more, the id is removed from the registry (MoreCompany then treats it as not installed), and that file is dropped from the list so it's read again next launch.

### Networking (host vs client)

None of its own. It's client-side: each player's copy only changes how their own game loads models. MoreCompany's sync (id strings) and which ids count as installed (`GetCosmeticsToSync`) are unchanged.

### Dependencies and integrations

- **Hard:** BepInExPack 5.4.2305, MoreCompany 1.14.0. The parts of MoreCompany it relies on were read from its source (1.14.0, `MainClass.cs`, `Cosmetics/CosmeticRegistry.cs`, `Cosmetics/CosmeticApplication.cs`, `CosmeticPatches.cs`, `ChatPatches.cs`); check them again when MoreCompany updates.
- **Soft:** LethalConfig (settings menu). No Coroner integration: it adds no way to die.
- **Other mods:** Crew Expendable reads `cosmeticInstances` (ids and slots, both on the stand-ins) and puts cosmetics on through `ApplyCosmetic`. Suit Tailor only uses MoreCompany's menu screen. LethalEmotesAPI puts your selection on its emote model through `ApplyCosmetic`. A mod that copies `cosmeticInstances[id].gameObject` itself, without `ApplyCosmetic`, would copy an empty stand-in (invisible, harmless) until the cosmetic is first worn. Such a mod should call the public `LazyCosmetics.Api.EnsureLoaded(id)` first; Cosmetics As Scrap does.
- **Public API (`src/LazyCosmetics/Api.cs`):** `Api.EnsureLoaded(string cosmeticId)` loads the real model if only the stand-in is in the registry (false: couldn't be loaded, now treated as not installed); `Api.IsLoaded(string cosmeticId)` says whether the registry holds the real model now. `Api.CreateIcon(string cosmeticId)` returns a new small icon texture the caller owns and destroys: `cosmeticInstances[id].icon` is a blank texture for this mod's cosmetics, so a mod that shows icons anywhere but MoreCompany's own menu needs it (or the player turns "Load icons when the menu opens" off). Main thread only. The names won't change.

## 3. Patched methods

| Type::Method | Patch kind | Can skip original? | Why |
|---|---|---|---|
| `MoreCompany.MainClass::RecursiveCosmeticLoad(string)` (MoreCompany 1.14.0) | Harmony prefix, from the preloader DLL | Yes, its first call only (the plugins folder), so it never recurses. Later calls (the fallbacks) run it unchanged | The scan this mod replaces |
| `MoreCompany.Cosmetics.CosmeticApplication::ApplyCosmetic(string, bool)` (MoreCompany 1.14.0) | Harmony prefix, from the plugin | Only when the cosmetic couldn't be loaded: returns `false` (as MoreCompany does for an id that isn't installed) | Loads the real cosmetic the first time it's needed |
| `MoreCompany.Cosmetics.CosmeticRegistry::PopulateCosmetics()` (MoreCompany 1.14.0) | Harmony postfix (priority `First`), from the plugin | No | Pairs the menu's new buttons with their cosmetics so their icons can be made when the menu shows |

No game (Assembly-CSharp) method is patched. Event subscriptions: `SceneManager.sceneLoaded` (single-scene loads only) and `SceneManager.sceneUnloaded` (a moon unloading: back in orbit) for letting go of cosmetics nobody wears.

## 4. Building

You need the .NET SDK. The csproj files read BepInEx, Harmony and the game's Unity DLLs from a mod manager profile and the game folder (paths at the top of each csproj; change them for your PC), MoreCompany 1.14.0 from the mod manager's cache and LethalConfig from a profile. Nothing is copied into any profile.

```
dotnet build -c Release src/LazyCosmetics.Preloader
dotnet build -c Release src/LazyCosmetics
python -I tools/package_release.py
```

The package (`release/LazyCosmetics-<version>.zip`) holds the manifest, icon, `release/README.md`, the changelog, LICENSE and the two DLLs (`BepInEx/patchers/LazyCosmetics/` and `BepInEx/plugins/LazyCosmetics/`). The packager refuses to build if a DLL is older than its source, if a decompiled DLL contains test code (Thunderstore's rule), if a file contains a private name or path, or if the versions disagree. The DLLs contain no test code in any configuration: the measuring probe is a separate plugin in `tools/` that only ever goes in a test profile.

## 5. Testing

Every run so far is one of our own automated checks (a probe plugin or the Modpack Builder smoke-test plugin drove the game); **nobody has played it by hand, and no two people have played it together yet**. The measured and LAN runs: 2026-12-06, Lethal Company v81, one Windows laptop (16 GB), with Modpack Builder's Core essentials, Sluka-CosmeticMegapack 1.2.0, LethalEmotesAPI 1.18.0, Suit Tailor 0.4.0, Crew Expendable 0.2.0 and Blame Finder installed. Full tables and how the runs work: [TESTING.md](TESTING.md); logs in [test-logs/](test-logs/).

- **Solo measured runs** (`tools/measure.sh`): 3 without the mod, 3 with it (one of them the first launch that builds the list). Every run checked, with real meshes: the menu preview wears the saved selection; 10 cosmetics tried on one by one all show; the local player, a Masked copying them and their dead body wear the selection. All passed with and without the mod.
- **Two-copy LAN runs** (two game copies on one PC): both with the mod, and host with / client without. Each side sees the other player's cosmetics in orbit and on the moon; the client's dead body wears them on both sides; the host's Masked copying the client wears them. 0 host/client differences; no errors from this mod (Blame Finder).
- **Fallback:** with the main setting off, MoreCompany loads every cosmetic itself (see TESTING.md).

**Not tested yet:** menu icons made when the menu opens, the list read as a stream, and letting go in orbit (they build, and none of it has been run in the game); play by two people; a pack with many cosmetic packs at once; mods that copy MoreCompany's cosmetics without `ApplyCosmetic` (e.g. Boneman's Cosmetics and Scrap Menu, closed source); the in-game (orbit) cosmetics menu; the safety net when the plugin fails to load (only reasoned about).

<details><summary>Every test run (12)</summary>

| Date | Mod version | Game | Players | Other mods | What was done | Result |
|---|---|---|---|---|---|---|
| 2026-12-06 | not installed (off-1, warm-up) | v81 | 1 (LAN host) | Test profile | Menu, try on 10, host, land, Masked, die | All checks PASS; 4356 MB at the menu |
| 2026-12-06 | not installed (off-3) | v81 | 1 | Test profile | Same | All PASS; menu 39.7 s, MoreCompany 1.94 s, 4180 MB at the menu |
| 2026-12-06 | not installed (off-4) | v81 | 1 | Test profile | Same | All PASS; menu 38.3 s, MoreCompany 1.89 s, 4175 MB |
| 2026-12-06 | 0.1.0, list deleted (on-first) | v81 | 1 | Test profile | Same | All PASS; menu 44.1 s, 2.37 s (40 files read), 3743 MB |
| 2026-12-06 | 0.1.0 (on-2) | v81 | 1 | Test profile | Same | All PASS; menu 36.4 s, 0.47 s, 3679 MB |
| 2026-12-06 | 0.1.0 (on-3) | v81 | 1 | Test profile | Same | All PASS; menu 36.0 s, 0.50 s, 3727 MB |
| 2026-12-06 | 0.1.0 both sides (lan-both) | v81 | 2 copies on one PC (automated) | Test profile | Host, join, land, client dies, Masked, back to orbit | All PASS; 0 differences |
| 2026-12-06 | 0.1.0 host only (lan-mixed) | v81 | 2 copies on one PC (automated) | Test profile | Same, client without the mod | All PASS; 0 differences |
| 2026-12-06 | 0.1.0, main setting off (setting-off) | v81 | 1 | Test profile | Same as the solo runs | MoreCompany loaded all 61 itself; all PASS; 4220 MB |
| 2026-12-11 | 0.2.0, no list | v81 | 1 | Test profile + 266 cosmetic files (Kayo Crew) | Launch, land | 266 files read in 12.6 s, progress logged every 100 |
| 2026-12-11 | 0.2.0, ready-made list in config/, own list deleted, every file's date changed | v81 | 1 | Same | Launch, land | 266 matched by fingerprint, 0 read, 0.24 s |
| 2026-12-12 | 0.2.1 with Cosmetics As Scrap 0.1.1 | v81 | 1 | Test profile + 2 cosmetic packs | Cosmetics As Scrap's self-test (Experimentation, Gordion) | Its pieces loaded each cosmetic through the public Api.EnsureLoaded on first show; 45/45 PASS, 0 errors from either mod |

</details>

## 6. Known limits (developer detail)

- **`cosmeticInstances[id].icon` is a blank texture** for this mod's cosmetics. A replacement cosmetics menu from another mod that reads it shows empty icons unless it calls `Api.CreateIcon` or the "Load icons when the menu opens" setting is off.
- **Menu icons appear over a few frames** when the cosmetics menu opens (64 a frame: about 0.6 s for 2,400 cosmetics at 60 fps, top of the list first).
- **Mods that copy `cosmeticInstances[id].gameObject` themselves** get an empty stand-in until the cosmetic has been worn once, unless they call `Api.EnsureLoaded` first.
- **Cosmetics nobody wears are let go at a full scene change or when a moon unloads**, so trying many on in orbit's in-game menu keeps them until the next landing is over (or you go back to the main menu).
