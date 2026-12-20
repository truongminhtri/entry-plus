#!/bin/bash
# Builds "Entry Plus.app" for macOS (self-contained: nothing else to install) into out/mac/.
#   mac/build-app.sh            -> Apple Silicon (osx-arm64)
#   mac/build-app.sh osx-x64    -> Intel Macs
# Needs the .NET 8 SDK (brew install dotnet@8). The app is signed ad hoc for this Mac only.
set -euo pipefail

RID="${1:-osx-arm64}"
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
PROJ="$ROOT/src/EntryPlus.Mac/EntryPlus.Mac.csproj"
OUT="$ROOT/out/mac/$RID"
APP="$OUT/Entry Plus.app"
PUB="$OUT/publish"

if ! command -v dotnet >/dev/null 2>&1; then
    for d in /opt/homebrew/opt/dotnet@8 /usr/local/opt/dotnet@8; do
        if [ -x "$d/bin/dotnet" ]; then
            export DOTNET_ROOT="$d/libexec"
            export PATH="$d/bin:$PATH"
        fi
    done
fi
export DOTNET_CLI_TELEMETRY_OPTOUT=1

VERSION=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$PROJ" | head -1)
echo "==> Entry Plus $VERSION for $RID"

rm -rf "$OUT"
# single file: loose .dll files keep their signature in extended attributes, which a zip can lose
dotnet publish "$PROJ" -c Release -r "$RID" --self-contained true \
    -p:PublishSingleFile=true -p:UseAppHost=true -p:PathMap="$ROOT=/src" -o "$PUB"

echo "==> Bundle"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp -R "$PUB/." "$APP/Contents/MacOS/"

# icon from the app's own logo
ICONSET="$OUT/EntryPlus.iconset"
mkdir -p "$ICONSET"
SRC="$ROOT/src/EntryPlus/Assets/EntryPlus.png"
for s in 16 32 128 256 512; do
    sips -z $s $s "$SRC" --out "$ICONSET/icon_${s}x${s}.png" >/dev/null
    d=$((s * 2))
    sips -z $d $d "$SRC" --out "$ICONSET/icon_${s}x${s}@2x.png" >/dev/null
done
iconutil -c icns "$ICONSET" -o "$APP/Contents/Resources/EntryPlus.icns"
rm -rf "$ICONSET"

cat > "$APP/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleName</key><string>Entry Plus</string>
    <key>CFBundleDisplayName</key><string>Entry Plus</string>
    <key>CFBundleIdentifier</key><string>io.github.truongminhtri.entryplus.mac</string>
    <key>CFBundleVersion</key><string>$VERSION</string>
    <key>CFBundleShortVersionString</key><string>$VERSION</string>
    <key>CFBundlePackageType</key><string>APPL</string>
    <key>CFBundleExecutable</key><string>Entry-Plus</string>
    <key>CFBundleIconFile</key><string>EntryPlus.icns</string>
    <key>LSMinimumSystemVersion</key><string>12.0</string>
    <key>NSHighResolutionCapable</key><true/>
    <key>LSApplicationCategoryType</key><string>public.app-category.utilities</string>
    <key>NSLocalNetworkUsageDescription</key>
    <string>Entry Plus talks to the car's head unit over the ENET cable (link-local 169.254.x.x): HSFZ announcement on UDP 6811, diagnostics on TCP 6801 and SSH on port 22.</string>
</dict>
</plist>
PLIST

# licences: Entry Plus's own (required by its terms) and those of the bundled libraries
cp "$ROOT/LICENSE.md" "$APP/Contents/Resources/LICENSE.md"
NUGET="${NUGET_PACKAGES:-$HOME/.nuget/packages}"
TP="$APP/Contents/Resources/ThirdPartyLicences"
mkdir -p "$TP"
python3 - "$ROOT/src/EntryPlus.Mac/obj/project.assets.json" "$NUGET" "$TP" "$RID" <<'PY'
import json, pathlib, re, shutil, sys
assets, nuget, out, rid = json.load(open(sys.argv[1])), pathlib.Path(sys.argv[2]), pathlib.Path(sys.argv[3]), sys.argv[4]
dirs = [(n, nuget / l["path"]) for n, l in assets["libraries"].items() if l["type"] == "package"]
dirs += [("Microsoft.NETCore.App.Runtime/" + p.name, p) for p in (nuget / ("microsoft.netcore.app.runtime." + rid)).glob("*")]
index = []
for name, d in sorted(dirs):
    spec = next(d.glob("*.nuspec")).read_text(encoding="utf-8-sig")
    get = lambda t: (re.search(r"<%s[^>]*>([^<]*)</%s>" % (t, t), spec) or [None, "-"])[1]
    index.append("%s | licence: %s | %s | %s" % (name, get("license"), get("copyright"), get("projectUrl")))
    for f in d.iterdir():
        if f.is_file() and re.match(r"(licen[sc]e|third-?party)", f.name, re.I):
            shutil.copy(f, out / (name.replace("/", "-") + "-" + f.name))
index.append(".NET runtime 8 | licence: MIT | Copyright (c) .NET Foundation and Contributors | https://dot.net/ (notices: System.IO.Pipelines-*)")
mit = """
MIT License (for every entry above marked MIT, with its own copyright line)

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation
files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy,
modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the
Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE
WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR
COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE,
ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
"""
(out / "INDEX.txt").write_text("\n".join(index) + "\n" + mit, encoding="utf-8")
PY

echo "==> Ad hoc signature"
codesign --force --deep --sign - "$APP"
codesign --verify --deep --strict "$APP"

echo "==> Zip"
PKG="$OUT/package"
ZIP="$OUT/Entry-Plus-$VERSION-mac-${RID#osx-}.zip"
mkdir -p "$PKG"
ditto "$APP" "$PKG/Entry Plus.app"
cp "$ROOT/LICENSE.md" "$ROOT/mac/README.md" "$PKG/"
ditto -c -k --norsrc "$PKG" "$ZIP"
rm -rf "$PKG"
shasum -a 256 "$ZIP"

echo "==> Done: $APP"
