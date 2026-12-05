#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
rid=${1:-osx-arm64}
case "$rid" in osx-arm64|osx-x64) ;; *) echo "Use osx-arm64 or osx-x64" >&2; exit 2 ;; esac
mkdir -p out
stage=$(mktemp -d "$PWD/out/mac-XXXXXXXX")
app="$stage/GTM.app/Contents"
mkdir -p "$app/MacOS"
"${DOTNET:-dotnet}" publish src/GTM.Launcher -c Release -r "$rid" --self-contained true --no-restore -o "$app/MacOS"
cat > "$app/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleIdentifier</key><string>com.goertek.gtm</string>
<key>CFBundleName</key><string>GTM</string>
<key>CFBundleDisplayName</key><string>Goertek Task Management</string>
<key>CFBundleExecutable</key><string>GTM</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleShortVersionString</key><string>0.3.2</string>
<key>CFBundleVersion</key><string>5</string>
<key>LSUIElement</key><true/>
</dict></plist>
PLIST
cat > "$stage/Start Demo.command" <<'COMMAND'
#!/bin/sh
exec open -na "$(dirname "$0")/GTM.app" --args --demo
COMMAND
cat > "$stage/Open GTM.command" <<'COMMAND'
#!/bin/sh
exec open -na "$(dirname "$0")/GTM.app"
COMMAND
chmod +x "$stage/"*.command "$app/MacOS/GTM"
cp README.md "$stage/"
cp -R docs "$stage/"
cp docs/DEMO-QUICKSTART.md "$stage/Quick start.md"
(cd "$stage" && zip -q -r "GTM-$rid.zip" GTM.app "Open GTM.command" "Start Demo.command" README.md "Quick start.md" docs)
mv "$stage/GTM-$rid.zip" "$PWD/out/GTM-$rid.zip"
echo "$PWD/out/GTM-$rid.zip"
