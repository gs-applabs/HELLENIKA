#!/bin/sh
# Production build of the Linux reader from a clean checkout (needs .NET 11 SDK).
set -eu
root=$(cd "$(dirname "$0")/.." && pwd); cd "$root"
export PYTHONUTF8=1
if [ ! -f Hellenika.Desktop.Wpf/Data/hellenika-content.zip ]; then
  python3 tools/join_offline_parts.py
  python3 tools/import_release_data.py "$(python3 -c 'import json;print(json.load(open("data/offline-parts.json"))["filename"])')"
fi
python3 tools/verify_consolidated.py
rm -rf dist/linux-publish
dotnet publish Hellenika.Linux/Hellenika.Linux.csproj -c Release -r linux-x64 --self-contained true -p:DebugType=None -o dist/linux-publish
dist/linux-publish/hellenika --smoke-core
sh installer/linux/package.sh dist/linux-publish dist/linux
