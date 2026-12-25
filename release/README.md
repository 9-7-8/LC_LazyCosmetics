# Lazy Cosmetics

![Lethal Company: tested on v81](https://img.shields.io/badge/Lethal%20Company-tested%20on%20v81-5b6ee1?style=flat-square&labelColor=1d1f24)
[![needs: BepInEx 5](https://img.shields.io/badge/needs-BepInEx%205-5b6ee1?style=flat-square&labelColor=1d1f24)](https://thunderstore.io/c/lethal-company/p/BepInEx/BepInExPack/)
[![needs: MoreCompany](https://img.shields.io/badge/needs-MoreCompany-5b6ee1?style=flat-square&labelColor=1d1f24)](https://thunderstore.io/c/lethal-company/p/notnotnotswipez/MoreCompany/)
[![LethalConfig: supported](https://img.shields.io/badge/LethalConfig-supported-5b6ee1?style=flat-square&labelColor=1d1f24)](https://thunderstore.io/c/lethal-company/p/AinaVT/LethalConfig/)
[![licence: GPL-3.0](https://img.shields.io/badge/licence-GPL--3.0-5b6ee1?style=flat-square&labelColor=1d1f24)](https://github.com/9-7-8/LC_LazyCosmetics/blob/HEAD/LICENSE)

**Love MoreCompany cosmetic packs, hate what they do to your load times and RAM?** MoreCompany loads **every hat, tail and accessory in every pack** before you even reach the main menu, and keeps them all in memory for the whole session, even the hundreds nobody is wearing. Lazy Cosmetics lets them sleep: each cosmetic loads the first time someone wears it or you try it on. With one big megapack in our test that meant **about 475 MB less memory at the main menu and about 390 MB less in orbit**, and a faster start.

Install it next to MoreCompany and forget about it: on by default, nothing to set up.

## Problems this helps with

- Lethal Company takes ages to start with MoreCompany cosmetic packs installed
- High RAM / memory use or out-of-memory crashes with lots of cosmetics
- MoreCompany is one of the slowest mods at startup in a modpack
- Wanting big cosmetic megapacks without slowing down the whole pack

## What you get

- **A lighter launch.** MoreCompany normally opens every cosmetic file before the main menu. With Lazy Cosmetics it reads a small list, and a cosmetic's model loads when something first puts it on.
- **Less memory.** Only cosmetics that someone is wearing, or that you are trying on, are in memory. The ones nobody wears any more are let go when you change between menu and ship and each time the ship is back in orbit.
- **Menu icons only while you look at them.** The icons in MoreCompany's cosmetics menu load when the menu opens and are freed when it closes.
- **Everything still shows:** the menu preview, other players, dead bodies, Masked, emotes (LethalEmotesAPI) and Crew Expendable's dead crews.
- **A safe fallback.** If anything looks wrong, MoreCompany loads everything its usual way, so no cosmetic goes missing.

| Our test: Sluka Cosmetic Megapack (40 cosmetic files) | Without | With Lazy Cosmetics |
|---|---|---|
| Memory at the main menu | 4.18 GB | **3.70 GB** |
| Memory in orbit | 5.31 GB | **4.92 GB** |
| Peak memory | 5.67 GB | **5.29 GB** |
| Time MoreCompany adds to startup | 1.9 s | **0.5 s** |
| Time to the main menu | 39.0 s | **36.2 s** |

Two launches each on Lethal Company v81, a 16 GB laptop, with MoreCompany 1.14.0 and a core mod set that includes Faster Load AssetBundles and BaconMemory. The more cosmetic packs you have, the more it saves.

## What it needs

- Lethal Company v81, BepInEx 5 and [MoreCompany](https://thunderstore.io/c/lethal-company/p/notnotnotswipez/MoreCompany/) 1.14.0.
- It is client-side: it only changes how your own game loads cosmetics. Cosmetics sync as usual, and players with and without it see each other's cosmetics.
- Works with LethalConfig, LethalEmotesAPI, Suit Tailor, Crew Expendable, Faster Load AssetBundles Patcher, BaconMemory and Cosmetics As Scrap.

## Settings

In LethalConfig in game, or `BepInEx/config/nine78.lazycosmetics.cfg`.

| Setting | Default | What it does |
|---|---|---|
| Load cosmetics when worn | on | The main switch. Off: MoreCompany loads every cosmetic at launch (needs a restart). |
| Forget cosmetics only looked at | on | Lets go of cosmetics nobody wears any more. |
| Load icons when the menu opens | on | Turn it off if another mod's cosmetics menu shows empty icons (needs a restart). |
| Icon size | 128 | Size of the menu icons, 32 to 512. Changing it means one slow start. |
| Rebuild list on next launch | off | Reads every cosmetic file again once. Only needed if something looks wrong. |

## Good to know

- The first launch after you add or update cosmetic packs is about as slow as without the mod. That is when it reads the packs once to make its list.
- Modpack makers can ship the list so players skip that slow launch: copy `BepInEx/cache/LazyCosmetics/cosmetics.bin` to `BepInEx/config/LazyCosmetics/cosmetics.bin`. In our test 266 cosmetic files went from 13 s to a quarter of a second.
- A cosmetic loads the first time it is worn. A very big one can cause a short hitch then.
- Menu icons fill in over a moment when the cosmetics menu opens, top of the list first.
- Another mod that copies MoreCompany's cosmetics without MoreCompany's own method gets an empty copy until the cosmetic is worn once. Mod makers: call `LazyCosmetics.Api.EnsureLoaded(id)` first.

To undo everything, remove the mod and delete `BepInEx/cache/LazyCosmetics`.

## Testing

Tested on Lethal Company v81 with MoreCompany 1.14.0 in automated runs: one player, and two copies of the game on one PC over LAN. The menu icons loading when the menu opens and the letting go in orbit have not been run in the game yet. It has not yet been played with a second player. Details and every run: [TESTING.md](https://github.com/9-7-8/LC_LazyCosmetics/blob/main/TESTING.md) and [DEVELOPERS.md](https://github.com/9-7-8/LC_LazyCosmetics/blob/main/DEVELOPERS.md) on GitHub.

## Links

- Source code and developer notes: [LC_LazyCosmetics on GitHub](https://github.com/9-7-8/LC_LazyCosmetics)
- Something broke? [Report it on GitHub](https://github.com/9-7-8/LC_LazyCosmetics/issues) with your `LogOutput.log` (check it for anything private first).

## Making a video?

We'd love to see our mods in YouTube videos. If you use one, please [open an issue on GitHub](https://github.com/9-7-8/LC_LazyCosmetics/issues/new) and leave us a comment with the link, so we can watch it.

## Licence and credits

GPL-3.0. Works inside [MoreCompany](https://thunderstore.io/c/lethal-company/p/notnotnotswipez/MoreCompany/) by notnotnotswipez (MIT); no MoreCompany code is copied. Uses [BepInEx](https://github.com/BepInEx/BepInEx) and [HarmonyX](https://github.com/BepInEx/HarmonyX); [LethalConfig](https://thunderstore.io/c/lethal-company/p/AinaVT/LethalConfig/) by AinaVT is optional.
