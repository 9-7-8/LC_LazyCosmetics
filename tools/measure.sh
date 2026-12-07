#!/bin/sh
# One measured solo launch of the MP-LazyCos test profile: sh tools/measure.sh <label> off|on|first
#   off   = without Lazy Cosmetics (MoreCompany loads everything, as normal)
#   on    = with Lazy Cosmetics (its list kept from the last launch)
#   first = with Lazy Cosmetics, list deleted first (the first launch after adding cosmetic packs)
# The probe (tools/probe) drives the run: menu, cosmetics screen, try on 10, host, land, Masked, die, quit.
# Results go to test-logs/<label>/. Won't start while the game is open. Test profile only.
HERE="$(cd "$(dirname "$0")/.." && pwd)"
P="$APPDATA/Thunderstore Mod Manager/DataFolder/LethalCompany/profiles/MP-LazyCos"
GAME="/c/Program Files (x86)/Steam/steamapps/common/Lethal Company/Lethal Company.exe"
# LZC_IGNORE_PID: a stuck copy of an earlier test run to leave out of the "is the game open" check
running() { tasklist //FI "IMAGENAME eq Lethal Company.exe" //NH | grep -i "lethal company" | grep -v " ${LZC_IGNORE_PID:-none} " | grep -qi "lethal company"; }
[ -n "$2" ] || { echo "usage: sh tools/measure.sh <label> off|on|first"; exit 2; }
running && { echo "Lethal Company is open: not measuring."; exit 2; }
[ -d "$P" ] || { echo "No MP-LazyCos profile"; exit 2; }
OUT="$HERE/test-logs/$1"; mkdir -p "$OUT"
mkdir -p "$P/BepInEx/plugins/LazyCosProbe"
cp "$HERE/tools/probe/bin/Release/netstandard2.1/LazyCosProbe.dll" "$P/BepInEx/plugins/LazyCosProbe/" || exit 2
mkdir -p "$P/BepInEx/patchers/LazyCosProbe"
cp "$HERE/tools/probe-patcher/bin/Release/netstandard2.1/LazyCosProbePatcher.dll" "$P/BepInEx/patchers/LazyCosProbe/" || exit 2
rm -rf "$P/BepInEx/plugins/9_7_8-LazyCosmetics" "$P/BepInEx/patchers/9_7_8-LazyCosmetics"
if [ "$2" != off ]; then
  mkdir -p "$P/BepInEx/plugins/9_7_8-LazyCosmetics" "$P/BepInEx/patchers/9_7_8-LazyCosmetics"
  cp "$HERE/src/LazyCosmetics/bin/Release/netstandard2.1/LazyCosmetics.dll" "$P/BepInEx/plugins/9_7_8-LazyCosmetics/"
  cp "$HERE/src/LazyCosmetics.Preloader/bin/Release/netstandard2.1/LazyCosmetics.Preloader.dll" "$P/BepInEx/patchers/9_7_8-LazyCosmetics/"
fi
[ "$2" = first ] && rm -rf "$P/BepInEx/cache/LazyCosmetics"
rm -f "$P/BepInEx/lzc-probe.txt" "$P/BepInEx/LogOutput.log" "$P/BepInEx/BlameFinder-report.txt"
# Blame Finder in every mod test (her rule)
sh "$HERE/../blame-finder/tools/add-to-profile.sh" "$P"
"$GAME" --doorstop-enabled true --doorstop-target-assembly "$(cygpath -w "$P/BepInEx/core/BepInEx.Preloader.dll")" \
  --lzc-probe --lzc-solo -screen-fullscreen 0 -screen-width 960 -screen-height 540 >/dev/null 2>&1 </dev/null &
i=0; until running; do i=$((i+1)); [ $i -gt 60 ] && { echo "The game didn't start."; exit 1; }; sleep 2; done
i=0; while running; do i=$((i+1)); [ $i -gt 330 ] && { echo "Still open after 11 minutes."; break; }; sleep 2; done
for f in lzc-probe.txt LogOutput.log BlameFinder-report.txt; do cp "$P/BepInEx/$f" "$OUT/" 2>/dev/null; done
cat "$OUT/lzc-probe.txt" 2>/dev/null || echo "No results: see $OUT/LogOutput.log"
grep -a "LazyCosmetics\|Lazy Cosmetics" "$OUT/LogOutput.log" | grep -av "Loaded .* on first use" | head -20
grep -a -A3 -i "slowest\|MoreCompany" "$OUT/BlameFinder-report.txt" | head -30
