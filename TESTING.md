# Lazy Cosmetics: testing (by: claude, reviewed: no)

Every run here is one of our own automated checks: a probe plugin (`tools/probe`, test profile only, never shipped) or the Modpack Builder smoke-test plugin drove the game. Nobody has played it by hand, and no two people have played it together yet.

## Test profile
`MP-LazyCos` (deleted after the runs): Modpack Builder's Core essentials (BepInExPack, MoreCompany 1.14.0, LethalLib, ReservedItemSlotCore, InputUtils, More_Suits, ReservedFlashlightSlot, LethalLevelLoader, Lategame_Upgrades, HookGenPatcher, LethalConfig, TooManySuits, FixPluginTypesSerialization, Coroner, MonoDetour, CSync, Interactive_Terminal_API, Faster Load AssetBundles Patcher, BaconMemory, Modpack Harmonizer 0.1.18), plus the big cosmetic pack **Sluka-CosmeticMegapack 1.2.0** (40 `.cosmetics` files, 127.6 MB on disk, 372 MB unpacked; the biggest MoreCompany pack in the 2026-12-04 friends pack) with its dependency JigglePhysicsPlugin, plus LethalEmotesAPI 1.18.0, Suit Tailor 0.4.0 and Crew Expendable 0.2.0 (the mods that must keep working), and Blame Finder. Saved selection for every run: `sluka.scrapbaby2` (hat, the biggest bundle, 53 MB unpacked), `sluka.jevilcollar` and `sluka.knife` (chest).

## How a measured run works
`tools/measure.sh <label> off|on|first` starts the game directly (LAN mode, 960x540 window) with the test profile, the probe plugin (`tools/probe`) and a timing patcher (`tools/probe-patcher`, times MoreCompany's and Lazy Cosmetics' `Awake`). The probe: reaches the main menu, waits 15 s, records; opens MoreCompany's cosmetics screen and checks the preview figure wears the selection with real meshes; tries on 10 other Sluka cosmetics one by one (as clicking would), timing each; closes the screen; hosts a LAN game on a throwaway save (deleted after); records in orbit; lands on Experimentation; spawns a Masked copying the local player and checks its cosmetics; kills the local player and checks the dead body's cosmetics; quits. "Commit" is Windows' private bytes (what running out of crashes the game), "textures" is Unity's `Texture.currentTextureMemory`. Faster Load AssetBundles Patcher (in the Core set) had already made its LZ4 copies of the Sluka bundles, which is why MoreCompany's own load is under 2 s here (the 2026-12-04 study measured 20 s for 14 packs without it).

## Measured results, 2026-12-06 (one player)

| Run | Mod | Main menu reached | MoreCompany Awake (+ Lazy Cosmetics Awake) | Commit at menu | Working set at menu | Textures at menu | Commit after trying on 10 | Commit in orbit | Commit landed | Peak commit | Checks |
|---|---|---|---|---|---|---|---|---|---|---|---|
| off-1 | without (warm-up, first launch of the profile) | 46.0 s | not timed | 4356 MB | 2154 MB | 939 MB | 4388 | 5497 | 5765 | 5840 | all PASS |
| off-3 | without | 39.7 s | 1942 ms | 4180 MB | 1854 MB | 939 MB | 4210 | 5327 | 5529 | 5717 | all PASS |
| off-4 | without | 38.3 s | 1888 ms | 4175 MB | 1849 MB | 939 MB | 4199 | 5287 | 5506 | 5620 | all PASS |
| on-first | with, list deleted first (first launch after adding packs) | 44.1 s | 486 + 1885 ms (40 files read) | 3743 MB | 1775 MB | 654 MB | 3881 | 4922 | 5151 | 5292 | all PASS |
| on-2 | with | 36.4 s | 424 + 42 ms | 3679 MB | 1712 MB | 654 MB | 3848 | 4911 | 5154 | 5281 | all PASS |
| on-3 | with | 36.0 s | 460 + 35 ms | 3727 MB | 1769 MB | 654 MB | 3897 | 4920 | 5250 | 5291 | all PASS |

Averages (off-3/off-4 vs on-2/on-3): MoreCompany's part of the launch **1.92 s → 0.48 s**; main menu **39.0 s → 36.2 s**; commit at the menu **4178 → 3703 MB (-475 MB)**; texture memory at the menu **939 → 654 MB (-285 MB)**; in orbit **5307 → 4916 MB (-391 MB)**; landed **5518 → 5202 MB (-316 MB)**; peak **5669 → 5286 MB (-383 MB)**. The first launch with a new list costs about what MoreCompany costs without the mod (Lazy Cosmetics read 40 files in 1.9 s).

Checks in every run (with and without the mod): menu preview wears the 3 saved cosmetics with meshes; 10 cosmetics tried on one by one all shown; the local player wears the 3 (hidden to themself, as MoreCompany does); a Masked copying the player wears all 3; the dead body wears all 3. First-use load times with the mod: 13-36 ms per cosmetic tried on in the menu; 94 ms for the biggest one (`sluka.scrapbaby2`, 53 MB unpacked). After going from the menu into the game, "Let go of 10 cosmetics only looked at; 3 still loaded" (the 3 worn ones); cosmetics with a model in memory went from 34 back to 24 (21 are MoreCompany's built-ins).

## Two-copy LAN runs (automated, two game copies on one PC)
`modpack-builder/tools/smoketest/lan.py run MP-LazyCos <out> --lzc-probe --lzc-floor=1000`: the smoke-test plugin hosts, joins, lands, collects scrap, the client dies on the moon, both return to orbit. The probe watches on both sides and the host spawns a Masked copying the client. Both copies wear the same 3 Sluka cosmetics (shared save folder).

| Run | Host | Client | Result |
|---|---|---|---|
| lan-both | with | with | Host and client each see the other player's 3 cosmetics (in orbit and on the moon), the client's dead body wears its 3 on both sides, the host's Masked copying the client wears all 3. 0 host/client differences. Blame Finder: 3 errors per side, none from this mod (LethalLevelLoader's `globalTimeSpeedMultiplier`, the game's settings coroutine, and a ragdoll "Invalid Destroy" also seen in runs without this mod). |
| lan-mixed | with | **without** (mod removed from the client copy) | Same checks, all PASS on both sides: the player without the mod sees the modded player's cosmetics and the other way round; dead body and Masked as above. 0 differences; the same 3 unrelated errors per side. |

## Fallback check
| Run | Setting | Result |
|---|---|---|
| setting-off (solo, same steps) | "Load cosmetics when worn" off | Log: "Turned off in the settings: MoreCompany loads every cosmetic as usual." All 61 cosmetics loaded with models (as without the mod), all 5 checks PASS, 4220 MB at the menu. |

## Every cosmetic pack at once, 2026-12-07 (one player)
Profile: a copy of a 254-plugin modpack (Faster Load AssetBundles Patcher removed, so its disk cache could not fill the disk) plus every MoreCompany cosmetic pack on Thunderstore that is not deprecated, NSFW or a modpack: 443 packs, 10,432 `.cosmetics` files, 8.59 GB, 5,407 different cosmetics (many re-uploads share IDs). Same probe steps as above, with the tester's own saved selection (14 cosmetics). PC: 16 GB RAM, 33 GB commit limit.

| Run | Main menu | MoreCompany Awake (+ Lazy Cosmetics) | Commit at menu | Commit in orbit | Commit landed | Peak commit |
|---|---|---|---|---|---|---|
| Modpack without the cosmetic packs | 157.6 s | 1.0 s | 10,659 MB | 11,411 MB | 11,605 MB | 12,215 MB |
| With the packs, **without** Lazy Cosmetics | never: closed at 204 s when the PC was out of memory (16.4 GB, 2,935 of 10,432 files read) | still loading | - | - | - | 16,436 MB |
| With the packs and Lazy Cosmetics, first launch (list built) | 670.2 s | 1.0 + 509.5 s | 10,569 MB | 11,450 MB | 11,798 MB | 12,491 MB |
| With the packs and Lazy Cosmetics, next launch | 165.3 s | 0.9 + 4.1 s | 10,273 MB | 11,269 MB | 11,608 MB | 12,324 MB |

All 5,428 cosmetics listed in the menu; 21 with a model in memory at the menu, 33-43 after trying on 10. The 14 saved cosmetics were worn by the menu figure, the player, a Masked and the dead body; one (`magicwesley.EvilEyes`) has no mesh renderer, so the probe's mesh check counted it as missing although it loaded. List and icon cache: 194 MB. No new errors on the next launch; on the first launch one cosmetic bundle logged a "unity_Lightmaps" texture error while being read (bundle content).

## Not tested yet
- Play by two people (multiplayer-test-plan.md row 17).
- Mods that copy MoreCompany's cosmetics without `ApplyCosmetic` (e.g. Boneman's Cosmetics and Scrap Menu, closed source).
- MoreCompany's in-game (orbit) cosmetics menu.
- The preloader's safety net when the plugin fails to load (only reasoned about).
- Without Faster Load AssetBundles (MoreCompany's own load would be much slower there, so the time saved would be bigger).

The first build of the timing patcher patched BepInEx's `Chainloader.Start` from a preloader `Initialize`; that loaded UnityEngine too early and the game never started (MissingMethodException in `set_hideFlags`). The released preloader was changed the same way before any run with it: it touches nothing in Unity until MoreCompany loads.
