#!/usr/bin/env bash
# Whether anything the web page is published from changed between two commits:
#
#   web_inputs.sh BASE [HEAD]    prints the changed inputs and exits 0, or says none changed and exits 1
#
# The inputs are what App.csproj builds from (the Sim, the host, the page, the icons), the build settings
# and scripts, and the workflows that publish it. Markdown under them is not. CI's web build check and the
# deploy (deploy-web.yml) both ask this, so the list is kept here once.
set -euo pipefail
base=$1 head=${2:-HEAD}
inputs='^(rebuild/Sim/|rebuild/Web/App/|rebuild/Web/Host/|assets/icons/|global\.json$|Directory\.Build\.props$|rebuild/Web/tools/(publish|web-build)\.sh$|\.github/workflows/(ci|deploy-web)\.yml$|\.github/scripts/web_inputs\.sh$)'
changed=$(git diff --name-only "$base" "$head" | grep -E "$inputs" | grep -v '\.md$' || true)
if [ -n "$changed" ]; then
  printf 'The page'"'"'s inputs changed:\n%s\n' "$changed"
else
  echo "Nothing the page is published from changed."
  exit 1
fi
