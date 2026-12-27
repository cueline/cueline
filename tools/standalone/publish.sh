#!/usr/bin/env bash
# Publishes cueline as a standalone program for one platform: a self-contained single-file executable,
# with the Playwright driver beside it, packed as one archive. Nothing needs .NET installed to run it.
#
#   tools/standalone/publish.sh <rid> <version> <output folder> [<program folder>]
#   tools/standalone/publish.sh linux-x64 2.0.0 dist
#   tools/standalone/publish.sh win-x64 2.0.0 - artifacts/program/win-x64
#
# <rid> is win-x64, linux-x64, osx-arm64 or osx-x64. Writes cueline-<version>-<rid>.tar.gz (a .zip for
# Windows) into the output folder and prints its path; with "-" as the output folder, no archive is made.
# A program folder also gets the program unpacked: what tools/release/pack-npm.ps1 puts in the npm
# platform package.
#
# Used by .github/workflows/release.yml for the archives attached to every GitHub Release, which
# .github/actions/cueline downloads, and for the npm platform packages; by hand, to build the program for
# one platform.
#
# Not trimmed and not AOT: the command line loads story assemblies and reads them by reflection, and
# trimming would cut away exactly what a story it has never seen needs. An osx-arm64 build has to be made
# on macOS, where the SDK signs the executable; an unsigned one is killed on Apple silicon. osx-x64 needs
# no signature and builds anywhere.
set -euo pipefail

rid="${1:?runtime identifier: win-x64, linux-x64, osx-arm64 or osx-x64}"
version="${2:?version, as in the tag without the v}"
output="${3:?output folder, or - for no archive}"
program="${4:-}"

[[ "$output" != - || -n "$program" ]] || { echo "publish.sh: with no archive (-), name a program folder." >&2; exit 1; }

here="$(cd "$(dirname "$0")" && pwd)"
repository="$(cd "$here/../.." && pwd)"
stage="$(mktemp -d)"
trap 'rm -rf "$stage"' EXIT
name="cueline-$version-$rid"

# What differs by platform: the program's name, the archive, and whether Windows' own OCR (cueline scan,
# carried in ocr/ beside the program) stays — only Windows can use it.
case "$rid" in
  win-*) built=Cueline.Cli.exe; exe=cueline.exe; archiver=zip; keep_ocr=true ;;
  *)     built=Cueline.Cli;     exe=cueline;     archiver=tar; keep_ocr=false ;;
esac

# Checked before the publish, not after a few minutes of it.
if [[ "$output" != - ]]; then
  command -v "$archiver" >/dev/null || { echo "publish.sh: '$archiver' is needed to pack the $rid program and is not on the PATH." >&2; exit 1; }
  mkdir -p "$output"
  output="$(cd "$output" && pwd)"
fi

# PackAsTool is the dotnet tool's; a self-contained program is not a tool. The Playwright driver of this
# platform only (Cueline.Cli.csproj also drops the build machine's driver from a runtime's publish).
dotnet publish "$repository/src/cli/Cueline.Cli/Cueline.Cli.csproj" \
  --configuration Release \
  --runtime "$rid" \
  --self-contained \
  -p:PublishSingleFile=true \
  -p:PackAsTool=false \
  -p:PlaywrightPlatform="$rid" \
  -p:DebugType=none \
  -p:Version="$version" \
  --output "$stage/$name" >&2

# The program is called what the tool is called. Documentation files of the libraries are not needed.
mv "$stage/$name/$built" "$stage/$name/$exe"
chmod +x "$stage/$name/$exe"
rm -f "$stage/$name"/*.xml "$stage/$name"/*.pdb
[[ "$keep_ocr" == true ]] || rm -rf "$stage/$name/ocr"

# The licence travels with the program, and so do the notices of what it carries (Playwright, the MCP
# SDK, Microsoft's libraries, with the full texts of their licences); ffmpeg and the voices are not in the
# archive and are fetched separately. The .NET runtime's own LICENSE.TXT and THIRD-PARTY-NOTICES.TXT are
# put in licenses/dotnet-runtime/ by the publish itself (Cueline.Cli.csproj, from the runtime pack it
# used); a program without them is not packed. A Windows program also needs the .NET Library License and,
# beside the OCR files, the Windows SDK licence.
needed=(licenses/dotnet-runtime/LICENSE.TXT licenses/dotnet-runtime/THIRD-PARTY-NOTICES.TXT)
[[ "$rid" != win-* ]] || needed+=(licenses/dotnet-runtime/DOTNET-LIBRARY-LICENSE.txt ocr/WINDOWS-SDK-LICENSE.txt)
for notice in "${needed[@]}"; do
  [[ -s "$stage/$name/$notice" ]] || { echo "publish.sh: the publish left out $notice; the program would be distributed without it." >&2; exit 1; }
done
cp "$repository/LICENSE" "$stage/$name/LICENSE.txt"
cp "$repository/THIRD-PARTY-NOTICES.md" "$stage/$name/THIRD-PARTY-NOTICES.md"

if [[ -n "$program" ]]; then
  mkdir -p "$program"
  cp -R "$stage/$name/." "$program/"
fi

[[ "$output" != - ]] || exit 0

# Not "a && b": a failure on the left of && does not stop a set -e script, and it would end with no
# archive and exit code 0.
if [[ "$archiver" == zip ]]; then
  (cd "$stage"; zip -qr "$output/$name.zip" "$name")
  echo "$output/$name.zip"
else
  tar -C "$stage" -czf "$output/$name.tar.gz" "$name"
  echo "$output/$name.tar.gz"
fi
