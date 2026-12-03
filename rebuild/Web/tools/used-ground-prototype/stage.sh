#!/usr/bin/env bash
# PROTOTYPE (issue #612): copies the page and the terrain art it reads into <out>, to serve or publish.
#   ./stage.sh <out> && node ../serve.mjs <out> 8190
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
out=${1:?usage: stage.sh <out>}
mkdir -p "$out/icons"
cp "$here"/index.html "$here"/page.js "$here"/scenes.js "$here"/terrain-core.prototype.js "$out"/
rm -rf "$out/icons/terrain" && cp -R "$here/../../../../assets/icons/terrain" "$out/icons/terrain"
