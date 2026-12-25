# Changelog

## 0.2.3
- Code clean-up; no change in behaviour.

## 0.2.2
- Less memory with big cosmetic packs: the icons in MoreCompany's cosmetics menu are now loaded when you open that menu and freed when you close it, not all at launch (about 38 MB with 2,400 cosmetics, and as much again that the game no longer sets aside while starting). They fill in over a moment, top of the list first. New setting "Load icons when the menu opens": turn it off if another mod's cosmetics menu shows empty icons.
- Cosmetics nobody wears any more (a player who left, something you only tried on) are also let go each time the ship is back in orbit, not only when you return to the main menu.
- For other mods: `LazyCosmetics.Api.CreateIcon(id)` gives a cosmetic's small icon.
- Not tested in the game yet.

## 0.2.1
- Public API for other mods: `LazyCosmetics.Api.EnsureLoaded(id)` (load a cosmetic's real model before copying it yourself) and `Api.IsLoaded(id)`. Cosmetics As Scrap uses it. Nothing else changed.

## 0.2.0
- Ready-made list: a modpack can ship the list of cosmetics in `BepInEx/config/LazyCosmetics/cosmetics.bin`. Files are matched by a quick fingerprint, not their date, so the list works on any install and only changed files are opened (266 files: 13 s to 0.24 s).
- While cosmetic files are read, progress is logged every 100 files (the slow first launch no longer looks frozen, and BepInEx's start-up splash stops reporting a hang).
- The list's format changed, so a 0.1.0 list is read again once.

## 0.1.0
- First version: MoreCompany cosmetics load the first time someone wears or previews one, from a list of cosmetics kept on disk. Cosmetics only tried on in the menu are let go on the next scene change. Falls back to MoreCompany's own loading if anything is off. LethalConfig settings.
