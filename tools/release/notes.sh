#!/usr/bin/env bash
# Prints the release notes of one version: its section of CHANGELOG.md, without the heading. A version
# with no section of its own ("## 0.3.0-preview.5 and earlier" covers the ones before it) gets a line
# that points at the changelog of its tag instead.
#
#   tools/release/notes.sh <tag> [<repository>]      e.g. tools/release/notes.sh v2.0.0 cueline/cueline
#
# Used by .github/workflows/release.yml for every tag, and by hand for a release made after the fact.
set -euo pipefail

tag="${1:?usage: notes.sh <tag> [<owner/repository>]}"
repository="${2:-${GITHUB_REPOSITORY:-cueline/cueline}}"
version="${tag#v}"
changelog="${CHANGELOG:-$(dirname "$0")/../../CHANGELOG.md}"   # CHANGELOG=<file>: the changelog of another commit

# The heading is "## <version>" followed by a space or the end of the line, so 2.1.0-preview.1 never
# takes the section of 2.1.0-preview.10.
section="$(awk -v v="$version" '
   { sub(/\r$/, "") }   # a CRLF checkout (Windows, WSL) reads the same
   /^## / { if (found) exit; heading = substr($0, 4); if (heading == v || index(heading, v " ") == 1) { found = 1; next } }
   found { print }
' "$changelog")"

# Blank lines at the start and the end of the section are dropped.
section="$(printf '%s\n' "$section" | sed -e '/./,$!d' | tac | sed -e '/./,$!d' | tac)"

if [[ -n "$section" ]]; then
   printf '%s\n' "$section"
else
   printf 'No entry of its own in the changelog: see [CHANGELOG.md](https://github.com/%s/blob/%s/CHANGELOG.md) at this tag.\n' "$repository" "$tag"
fi
