"""python -I tools/package_release.py
Builds the mod in Release, checks the DLL has no test code, then makes the Thunderstore-format package
release/978s_Performance_Fixes-<version>.zip. It never posts anything. With --check it stops after the checks."""
import glob, json, os, re, struct, subprocess, sys, zipfile

R = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
at = lambda *p: os.path.join(R, *p)
src = at("src", "PerformanceFixes")
version = re.search(r"<Version>([0-9.]+)</Version>", open(os.path.join(src, "PerformanceFixes.csproj"), encoding="utf-8").read()).group(1)
assert int(version.split(".")[0]) == 0, "no 1.0.0 without her explicit permission"
assert f'Version = "{version}"' in open(os.path.join(src, "Plugin.cs"), encoding="utf-8").read(), "Plugin.cs has another version"
assert re.search(rf"^## {re.escape(version)}$", open(at("release", "CHANGELOG.md"), encoding="utf-8").read(), re.M), "no changelog entry for " + version

manifest = {
    "name": "978s_Performance_Fixes",
    "version_number": version,
    "website_url": "https://github.com/9-7-8/LC_PerformanceFixes",
    "description": "Memory and freeze fixes other performance mods don't cover: suit pictures load only when seen or worn, no long freeze and 1.5 GB jump on Vow with Universal Radar, and an optional texture cap.",
    "dependencies": ["BepInEx-BepInExPack-5.4.2305"],
}
assert len(manifest["description"]) <= 250, len(manifest["description"])
with open(at("release", "icon.png"), "rb") as f:
    assert struct.unpack(">II", f.read(24)[16:24]) == (256, 256), "the icon must be 256x256"

dll = os.path.join(src, "bin", "Release", "netstandard2.1", "PerformanceFixes.dll")
subprocess.run(["dotnet", "build", "-c", "Release", src, "-v", "q", "-nologo"], check=True)
psrc = at("src", "PerformanceFixes.Patcher")
pdll = os.path.join(psrc, "bin", "Release", "netstandard2.1", "PerformanceFixes.Patcher.dll")
subprocess.run(["dotnet", "build", "-c", "Release", psrc, "-v", "q", "-nologo"], check=True)
assert f"<Version>{version}</Version>" in open(os.path.join(psrc, "PerformanceFixes.Patcher.csproj"), encoding="utf-8").read(), "the patcher has another version"
for s_ in glob.glob(os.path.join(psrc, "*.cs")): assert os.path.getmtime(pdll) >= os.path.getmtime(s_), "build the patcher again"
for s in glob.glob(os.path.join(src, "*.cs")) + [os.path.join(src, "PerformanceFixes.csproj")]:
    assert os.path.getmtime(dll) >= os.path.getmtime(s), "build again: " + os.path.basename(s) + " is newer than the DLL"

# No test harness in a release build.
ilspy = os.path.join(os.path.expanduser("~"), ".dotnet", "tools", "ilspycmd")
listing = subprocess.run([ilspy, "-l", "c", dll], capture_output=True, text=True, check=True).stdout
classes = [l.split(None, 1)[1] for l in listing.splitlines() if l.startswith("Class ")]
assert "PerformanceFixes.Plugin" in classes, "ilspycmd listed no classes: " + listing
test_code = [c for c in classes if any(w in c for w in ("SelfTest", "TestLog", "Smoke", "Probe"))]
assert not test_code, "the release DLL has test code: " + ", ".join(test_code)
code = subprocess.run([ilspy, dll], capture_output=True, text=True, encoding="utf-8", errors="replace")
assert code.returncode == 0 and "class Plugin" in code.stdout, "ilspycmd could not decompile the DLL: " + code.stderr[-300:]
found = sorted(set(re.findall(r"--ram-|--pf-test|SelfTest|RamProbe", code.stdout)))
assert not found, "the release DLL has test code in it: " + ", ".join(found)
assert '"Texture cap", TextureCapLevel.Max1024' in open(os.path.join(src, "Plugin.cs"), encoding="utf-8").read() and "RadarDetail.Medium" in open(os.path.join(src, "Plugin.cs"), encoding="utf-8").read(), "defaults changed (her calls: cap Off, radar Medium)"
assert '"Lazy suit pictures", true' in open(os.path.join(src, "Plugin.cs"), encoding="utf-8").read(), "lazy suits default changed (her call 2026-12-24: on)"
print("no test code in the release DLL (" + str(len(classes)) + " classes)")
if "--check" in sys.argv: sys.exit(0)

out = at("release", f"978s_Performance_Fixes-{version}.zip")
inner = "BepInEx/plugins/PerformanceFixes/PerformanceFixes.dll"
pinner = "BepInEx/patchers/PerformanceFixes/PerformanceFixes.Patcher.dll"
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
    z.writestr("manifest.json", json.dumps(manifest, indent=2))
    for name in ("icon.png", "README.md", "CHANGELOG.md"): z.write(at("release", name), name)
    z.write(at("LICENSE"), "LICENSE")
    z.write(dll, inner)
    z.write(pdll, pinner)
with zipfile.ZipFile(out) as z:
    assert set(z.namelist()) == {"manifest.json", "icon.png", "README.md", "CHANGELOG.md", "LICENSE", inner, pinner}, z.namelist()
    for i in z.infolist(): print("  ", i.filename, i.file_size)
# private names, user paths, session ids: in the DLL and every packaged text
r = subprocess.run([sys.executable, "-I", at("tools", "check_private.py"), dll, pdll, at("release", "README.md"), at("release", "CHANGELOG.md"), at("README.md"), at("DEVELOPERS.md")])
assert r.returncode == 0, "check_private found something"
print("PACKAGE", out, os.path.getsize(out) // 1024, "KB")
