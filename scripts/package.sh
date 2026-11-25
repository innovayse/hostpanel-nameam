#!/usr/bin/env sh
#
# Stages the plugin folder that is signed and zipped.
#
# Usage: scripts/package.sh <output-dir>
#
# The folder holds exactly seven things: the plugin assembly, plugin.json, CHANGELOG.md, assets/icon.png (the icon
# plugin.json names), the licence, the NOTICE and screenshots/ (the images the marketplace shows, read from the
# package). Never copy the build output wholesale. That folder also holds Hostpanel.Sdk.dll and the
# Microsoft.Extensions.* assemblies; the host refuses a package that carries an assembly it already provides
# (PLUGIN_HOST_ASSEMBLY_REFUSED), and a second copy of the SDK would give the process two distinct plugin contracts
# after which every cast in the host fails.
#
# Run it after `dotnet build src/Innovayse.Hostpanel.Plugins.NameAm -c Release`. It never signs: the signature is
# added by the release workflow, which is the only place the private key exists.
set -eu

if [ "$#" -ne 1 ]; then
  echo "usage: $0 <output-dir>" >&2
  exit 2
fi

out="$1"
build="src/Innovayse.Hostpanel.Plugins.NameAm/bin/Release/net8.0"

if [ ! -f "$build/Innovayse.Hostpanel.Plugins.NameAm.dll" ]; then
  echo "$build/Innovayse.Hostpanel.Plugins.NameAm.dll is missing:" >&2
  echo "build src/Innovayse.Hostpanel.Plugins.NameAm in Release first." >&2
  exit 1
fi

# The folder must be new: a stale file left from an earlier run would be signed along with the rest.
# The script never deletes anything, so an existing folder is a reason to stop, not to clean up.
if [ -e "$out" ]; then
  echo "$out already exists: remove it yourself or choose another folder." >&2
  exit 1
fi
mkdir -p -- "$out"
cp -- "$build/Innovayse.Hostpanel.Plugins.NameAm.dll" "$out/"
cp -- plugin.json "$out/"
cp -- CHANGELOG.md "$out/"
mkdir -p -- "$out/assets"
cp -- assets/icon.png "$out/assets/"
cp -- LICENSE "$out/"
cp -- NOTICE "$out/"
mkdir -p -- "$out/screenshots"
cp -- screenshots/*.webp "$out/screenshots/"

echo "Staged $out:"
ls -1 "$out"
