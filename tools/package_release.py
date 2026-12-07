"""python -I tools/package_release.py
Builds release/LazyCosmetics-<version>.zip (Thunderstore layout, also the GitHub release asset). Two DLLs: the preloader
patcher goes in BepInEx/patchers, the plugin in BepInEx/plugins. Build both first:
  dotnet build -c Release src/LazyCosmetics.Preloader && dotnet build -c Release src/LazyCosmetics"""
import json, os, re, struct, subprocess, sys, zipfile

R = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
at = lambda *p: os.path.join(R, *p)

# Thunderstore's rule: no test code in a release. Searched for in each decompiled DLL.
TEST_CODE = [r"\bSelfTest", r"selftest", r"smoketest", r"\bclass \w*Test\w*\b", r"\bGetCommandLineArgs\b",
             r"\bGetEnvironmentVariable\b", r"\bTestLog\b", r"lzc\.probe", r"--lzc"]

def test_code_in(dll, must):
    ilspy = os.path.join(os.path.expanduser("~"), ".dotnet", "tools", "ilspycmd")
    code = subprocess.run([ilspy, dll], capture_output=True, text=True, check=True).stdout
    assert must in code, "couldn't decompile " + dll
    return [p for p in TEST_CODE if re.search(p, code, re.I if p.islower() else 0)]

version = re.search(r"<Version>([0-9.]+)</Version>", open(at("src", "LazyCosmetics", "LazyCosmetics.csproj"), encoding="utf-8").read()).group(1)
pre_version = re.search(r"<Version>([0-9.]+)</Version>", open(at("src", "LazyCosmetics.Preloader", "LazyCosmetics.Preloader.csproj"), encoding="utf-8").read()).group(1)
assert version == pre_version, "the two csproj versions differ"
assert f'Version = "{version}"' in open(at("src", "LazyCosmetics", "Plugin.cs"), encoding="utf-8").read(), "Plugin.cs Version differs from the csproj"
assert f"## {version}\n" in open(at("release", "CHANGELOG.md"), encoding="utf-8").read(), "no changelog entry for " + version

manifest = {
    "name": "LazyCosmetics",
    "version_number": version,
    "website_url": "https://github.com/9-7-8/LC_LazyCosmetics",
    "description": "Big MoreCompany cosmetic packs without the long launch and the memory: cosmetics load only when someone wears or previews one. Faster startup, less RAM. Client-side.",
    "dependencies": ["BepInEx-BepInExPack-5.4.2305", "notnotnotswipez-MoreCompany-1.14.0"],
}
assert len(manifest["description"]) <= 250, len(manifest["description"])
with open(at("release", "icon.png"), "rb") as f:
    assert struct.unpack(">II", f.read(24)[16:24]) == (256, 256), "the icon must be 256x256"

dlls = {
    "BepInEx/plugins/LazyCosmetics/LazyCosmetics.dll": (at("src", "LazyCosmetics", "bin", "Release", "netstandard2.1", "LazyCosmetics.dll"), "src/LazyCosmetics", "class Lazy"),
    "BepInEx/patchers/LazyCosmetics/LazyCosmetics.Preloader.dll": (at("src", "LazyCosmetics.Preloader", "bin", "Release", "netstandard2.1", "LazyCosmetics.Preloader.dll"), "src/LazyCosmetics.Preloader", "class Patcher"),
}
for dest, (dll, src, must) in dlls.items():
    for name in sorted(n for n in os.listdir(at(*src.split("/"))) if n.endswith((".cs", ".csproj"))):
        assert os.path.getmtime(dll) >= os.path.getmtime(at(*src.split("/"), name)), "build again: " + name + " is newer than " + os.path.basename(dll)
    found = test_code_in(dll, must)
    if found: sys.exit(f"test code in {os.path.basename(dll)}, not packaging: " + ", ".join(found))
print("release DLLs: no test code")

out = at("release", f"LazyCosmetics-{version}.zip")
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
    z.writestr("manifest.json", json.dumps(manifest, indent=2))
    for name in ("icon.png", "README.md", "CHANGELOG.md"): z.write(at("release", name), name)
    z.write(at("LICENSE"), "LICENSE")
    for dest, (dll, _, _) in dlls.items(): z.write(dll, dest)
print("PACKAGE", out, os.path.getsize(out) // 1024, "KB; description", len(manifest["description"]), "characters")
with zipfile.ZipFile(out) as z:
    for i in z.infolist(): print("  ", i.filename, i.file_size)
    for i in z.infolist():
        data = z.read(i).lower()
        for word in (b"is" + b"abe", b"ix" + b"ora", b"c:\\users", b"c:/users"):
            assert word not in data and word.decode().encode("utf-16-le") not in data, (i.filename, "contains a private name or path")
print("no private names in the package")
