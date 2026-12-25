# Lazy Cosmetics

![Lethal Company: tested on v81](https://img.shields.io/badge/Lethal%20Company-tested%20on%20v81-5b6ee1?style=flat-square&labelColor=1d1f24)
[![needs: BepInEx 5](https://img.shields.io/badge/needs-BepInEx%205-5b6ee1?style=flat-square&labelColor=1d1f24)](https://thunderstore.io/c/lethal-company/p/BepInEx/BepInExPack/)
[![needs: MoreCompany](https://img.shields.io/badge/needs-MoreCompany-5b6ee1?style=flat-square&labelColor=1d1f24)](https://thunderstore.io/c/lethal-company/p/notnotnotswipez/MoreCompany/)
[![LethalConfig: supported](https://img.shields.io/badge/LethalConfig-supported-5b6ee1?style=flat-square&labelColor=1d1f24)](https://thunderstore.io/c/lethal-company/p/AinaVT/LethalConfig/)
[![licence: GPL-3.0](https://img.shields.io/badge/licence-GPL--3.0-5b6ee1?style=flat-square&labelColor=1d1f24)](https://github.com/9-7-8/LC_LazyCosmetics/blob/HEAD/LICENSE)

**Love MoreCompany cosmetic packs, hate what they do to your load times and RAM?** MoreCompany loads **every hat, tail and accessory in every pack** before you even reach the main menu, and keeps them all in memory for the whole session, even the hundreds nobody is wearing. Lazy Cosmetics lets them sleep: each cosmetic loads only the first time someone actually wears it or you try it on. With one big megapack in our test that meant **about 475 MB less memory at the main menu and about 390 MB less in a game**, and a faster start.

Install it next to MoreCompany and forget about it: on by default, nothing to set up.

## Why install it

- **Big cosmetic packs stop costing you at launch.** MoreCompany normally opens every cosmetic file before the main menu. With Lazy Cosmetics it reads a small list instead.
- **Far less memory.** Only the cosmetics someone is actually wearing (or that you're trying on) are in memory, not every hat in every pack.
- **Nothing changes for your friends.** Cosmetics sync exactly as before, by name. Players with and without it see each other's cosmetics. It's client-side.
- **Everything still shows:** the menu preview, other players, dead bodies, Masked, emotes (LethalEmotesAPI) and Crew Expendable's dead crews.
- **Safe by design.** If anything looks off, it hands the job back to MoreCompany, which loads everything the usual way. No cosmetic goes missing.

## Problems this helps with

- Lethal Company takes ages to start with MoreCompany cosmetic packs installed
- High RAM / memory use or out-of-memory crashes with lots of cosmetics
- MoreCompany is one of the slowest mods at startup in a modpack
- Wanting big cosmetic megapacks without slowing down the whole pack

## How much does it save?

Measured with the **Sluka Cosmetic Megapack** (40 cosmetics) on Lethal Company v81, with MoreCompany and a typical set of core mods (including Faster Load AssetBundles and BaconMemory):

| | Without Lazy Cosmetics | With Lazy Cosmetics |
|---|---|---|
| Memory at the main menu | 4.18 GB | **3.70 GB** |
| Memory in orbit | 5.31 GB | **4.92 GB** |
| Peak memory | 5.67 GB | **5.29 GB** |
| Time MoreCompany adds to startup | 1.9 s | **0.5 s** |
| Time to the main menu | 39.0 s | **36.2 s** |

*Two launches each, one 16 GB laptop. "Memory" is what Windows calls commit; running out of it is what crashes the game. The more cosmetic packs you have, the more it saves: the menu numbers above are for one pack.*

## How it works

The first time you launch with it, it reads your cosmetic packs once and saves a small list (names, body slots and little icons). From then on MoreCompany's menu is filled from that list, and the real 3D model of a cosmetic is loaded the moment something puts it on: your preview in the menu, a player in your lobby, a dead body, a Masked. Cosmetics you only tried on are let go again when you go into a game.

## Good to know

- **The first launch after you add or update cosmetic packs is still slow** (about as slow as without the mod): that's when it reads the packs once to make its list. **Modpack makers:** ship that list (`BepInEx/cache/LazyCosmetics/cosmetics.bin`, copied to `BepInEx/config/LazyCosmetics/cosmetics.bin`) and your players' first launch skips this too: 266 cosmetic files went from 13 s to a quarter of a second in our test. Every launch after that is the fast one.
- **The first time a cosmetic is worn, it loads then.** Usually you won't notice; a very big cosmetic can cause a short hitch the first time someone puts it on.
- **Trying cosmetics on in the menu** loads them; the ones you don't keep are let go when you go into a game.
- **Another mod that copies MoreCompany's cosmetics without MoreCompany's own method** would get an empty copy until the cosmetic is worn once. None of the mods we tested does this.
- **Settings** (all in LethalConfig): the main switch, letting go of cosmetics nobody wears, loading the menu's icons only while the menu is open, icon size, and a "rebuild the list" button.

## Testing

Tested on Lethal Company v81 with MoreCompany 1.14.0, our Core essentials set, and the Sluka Cosmetic Megapack, in automated runs (a test plugin drove the game) by one player and by two game copies on one PC over LAN. **Nobody has played it with a second person yet**, so this is a pre-release. Details and every run: [TESTING.md on GitHub](https://github.com/9-7-8/LC_LazyCosmetics/blob/HEAD/TESTING.md).

<details><summary>Every test run</summary>

| Date | Version | Players | What was done | Result |
|---|---|---|---|---|
| 2026-12-06 | not installed (3 runs) | 1 | Menu, try on 10 cosmetics, host, land, Masked, die | All checks passed; 4.18 GB at the menu |
| 2026-12-06 | 0.1.0 (3 runs, one building the list) | 1 | Same | All checks passed; 3.70 GB at the menu |
| 2026-12-06 | 0.1.0, both copies | 2 game copies on one PC (automated) | Join, land, a player dies, Masked | Both see each other's cosmetics, on the body and the Masked |
| 2026-12-06 | 0.1.0 on the host only | 2 game copies on one PC (automated) | Same | Same: works with a player who doesn't have it |
| 2026-12-06 | 0.1.0, main setting off | 1 | Same as the solo runs | MoreCompany loaded everything itself, all checks passed |
| 2026-12-12 | 0.2.1 with Cosmetics As Scrap 0.1.1 | 1 | Cosmetics As Scrap's self-test | Its pieces loaded their cosmetics through the new public API; all 45 checks passed |

</details>

## Works with

MoreCompany 1.14.0 (required), LethalConfig, LethalEmotesAPI, Suit Tailor, Crew Expendable, Faster Load AssetBundles Patcher, BaconMemory, Cosmetics As Scrap. Source and developer notes: [GitHub](https://github.com/9-7-8/LC_LazyCosmetics).

**For mod makers:** if your mod copies a cosmetic out of `CosmeticRegistry.cosmeticInstances` itself (not through `ApplyCosmetic`), call `LazyCosmetics.Api.EnsureLoaded(id)` first, or you copy an empty stand-in. `Api.IsLoaded(id)` tells you whether the real model is in place.

## Making a video?

**We'd love to see our mods in YouTube videos!** If you use one, please [open an issue on GitHub](https://github.com/9-7-8/LC_LazyCosmetics/issues/new) and leave us a comment with the link, so we can watch it.
