# Lazy Cosmetics (LC_LazyCosmetics): read this first

A Lethal Company mod by the user (queue item 5ga, 2026-12-06; her words: "Build this, since it has such huge savings. Pick one BIG cosmetic pack to use to test this."). MoreCompany normally opens every `.cosmetics` file at launch and keeps every model in memory. With this mod MoreCompany sees cheap stand-ins (id, body slot, small icon) from a list on disk, and each real cosmetic loads the first time something puts it on. The study it was built from: `../mod-research/morecompany/STUDY-lazy-cosmetics-2026-12-06.md`.

- **Repo:** github.com/9-7-8/LC_LazyCosmetics (public). Commit **and push** after every set of changes, only when the build succeeds. Never put the user's name in any file; the pre-push hook checks.
- **Releases:** GitHub pre-releases only for now (her rule: pre-release until two people have played it). No Thunderstore (on hold). Not in the Friends Pack (it has no big cosmetic packs).
- **Two DLLs:** `BepInEx/patchers/LazyCosmetics/LazyCosmetics.Preloader.dll` (skips MoreCompany's scan; has to be in place before MoreCompany's Awake) and `BepInEx/plugins/LazyCosmetics/LazyCosmetics.dll` (the list, the stand-ins, loading on first use, LethalConfig settings).
- **Build:** `dotnet build -c Release src/LazyCosmetics.Preloader` and `dotnet build -c Release src/LazyCosmetics`. Neither copies itself into a profile. Never copy a build into a profile while the game runs.
- **Package:** `python -I tools/package_release.py` (refuses test code and private names).
- **Log:** lines from `Lazy Cosmetics` and `LazyCosmetics.Preloader` in `BepInEx/LogOutput.log`.

## How it works
1. The preloader patcher hooks `AppDomain.AssemblyLoad`; when MoreCompany.dll loads it puts a Harmony prefix on `MoreCompany.MainClass.RecursiveCosmeticLoad(string)` that skips the first call and remembers it (AppDomain data `LazyCosmetics.Skipped`). Nothing is patched if `LazyCosmetics.dll` isn't in plugins.
2. The plugin (hard dependency on MoreCompany, so it runs right after it) reads `BepInEx/cache/LazyCosmetics/cosmetics.bin`. Files are keyed by path under plugins + size + last-write time; new or changed files are opened once (ids, slot, prefab name, icon shrunk to 128 px and DXT-compressed), then unloaded with `Unload(true)`.
3. It registers one hidden, inactive stand-in `CosmeticInstance` per cosmetic in `CosmeticRegistry.cosmeticInstances`, in MoreCompany's order and with its disabled/duplicate rules. Every stand-in's `icon` is one shared blank texture; the list is read as a stream and the icons stay on disk (0.2.2).
4. A prefix on `CosmeticApplication.ApplyCosmetic` loads the real prefab (only that one asset) the first time it's asked for, swaps it into the registry, and gives it the small icon.
5. A postfix on `CosmeticRegistry.PopulateCosmetics` pairs the menu's buttons with their cosmetics; `MenuIcons` (a component on the button list) makes the icons while the list is on screen and destroys them when it's hidden (0.2.2; setting "Load icons when the menu opens").
6. On a full scene change (menu to ship, ship to menu) and when a moon unloads (0.2.2) cosmetics nobody wears are let go: not selected, not in `MainClass.playerIdsAndCosmetics`, no live copy. Unity frees them when nothing refers to them.
7. Fallbacks: setting off, or any error at launch: MoreCompany's own scan runs. The plugin never loads: the preloader runs MoreCompany's scan at the end of `Chainloader.Start`. A file it can't read: loaded the MoreCompany way. A cosmetic that fails to load later: treated as not installed, and its file is read again next launch.

Check again when MoreCompany updates: `MainClass.Awake`/`RecursiveCosmeticLoad`, `CosmeticRegistry.LoadCosmeticsFromBundle`, `CosmeticRegistry.PopulateCosmetics` (one button per registry entry, in order, `Icon` child with a `RawImage`), `CosmeticApplication.ApplyCosmetic` (source in `../mod-research/morecompany/src`).

## Map
| Path | What |
|---|---|
| `src/LazyCosmetics.Preloader/Patcher.cs` | Skips MoreCompany's scan; safety net after all plugins load |
| `src/LazyCosmetics/Plugin.cs` | Settings, fallback, the ApplyCosmetic prefix |
| `src/LazyCosmetics/Lazy.cs` | The list, stand-ins, loading on first use, letting go |
| `src/LazyCosmetics/CosmeticList.cs` | The list file on disk; `IconReader` reads single icons back from it |
| `src/LazyCosmetics/MenuIcons.cs` | The menu's icons, made while the menu is on screen |
| `tools/measure.sh`, `tools/probe/`, `tools/probe-patcher/` | Measured solo runs in the `MP-LazyCos` test profile only (never shipped) |
| `TESTING.md`, `test-logs/` | Results |
