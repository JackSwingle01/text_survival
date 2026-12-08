#!/usr/bin/env bash
# The world fingerprint: a hash of what the Sim does, for proving a change alters no behaviour.
# Each seed starts a world, plays commands.txt through the CLI (a few days: travel, forage, fire,
# building, eating, sleeping, with every animal and NPC living alongside) and hashes the CLI's output
# and the final save. Equal fingerprints on two builds mean the same play gave the same words and
# the same world.
#
#   fingerprint.sh                    this tree's fingerprint, one line per seed and a total
#   fingerprint.sh --against <ref>    also builds <ref> in a temporary worktree and compares; exits 1
#                                     on a difference and prints the first lines that differ
#
# A rename of a saved field changes the save, so it changes the fingerprint: that is a save format
# change, not a refactor. Seeds run in parallel; set SEEDS to choose them.
set -euo pipefail

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
repo="$(git -C "$here" rev-parse --show-toplevel)"
commands="$here/commands.txt"
read -r -a seeds <<<"${SEEDS:-1 2 3 4}"
work="$(mktemp -d)"
trap 'git -C "$repo" worktree remove --force "$work/base-tree" >/dev/null 2>&1 || true; rm -rf "$work"' EXIT

# Prints "<seed> <hash>" per seed, then "world <hash>", for the tree at $1; keeps each run's output in $2.
fingerprint() {
  local tree="$1" runs="$2"
  mkdir -p "$runs/bin"
  dotnet build "$tree/rebuild/Cli" -c Release -o "$runs/bin" -v quiet -nologo >"$runs/build.log" 2>&1 ||
    {
      cat "$runs/build.log" >&2
      echo "build failed: $tree" >&2
      return 1
    }
  for seed in "${seeds[@]}"; do
    (mkdir -p "$runs/$seed" && cd "$runs/$seed" &&
      {
        cat "$commands"
        echo "save world.json"
      } | dotnet "$runs/bin/Cli.dll" --seed "$seed" >out.txt 2>&1) &
  done
  wait
  for seed in "${seeds[@]}"; do
    [ -f "$runs/$seed/world.json" ] || {
      echo "seed $seed made no save:" >&2
      tail -5 "$runs/$seed/out.txt" >&2
      return 1
    }
    echo "$seed $(cat "$runs/$seed/out.txt" "$runs/$seed/world.json" | sha256sum | cut -c1-16)"
  done | tee "$runs/seeds.txt"
  echo "world $(sha256sum <"$runs/seeds.txt" | cut -c1-16)"
}

if [ "${1:-}" != "--against" ]; then
  fingerprint "$repo" "$work/head"
  exit 0
fi

ref="${2:?usage: fingerprint.sh --against <ref>}"
git -C "$repo" worktree add --detach "$work/base-tree" "$ref" >/dev/null 2>&1
echo "== $ref"
fingerprint "$work/base-tree" "$work/base"
echo "== this tree"
fingerprint "$repo" "$work/head"
if cmp -s "$work/base/seeds.txt" "$work/head/seeds.txt"; then
  echo "same: no behaviour change on seeds ${seeds[*]}"
  exit 0
fi
for seed in "${seeds[@]}"; do
  for f in out.txt world.json; do
    if ! cmp -s "$work/base/$seed/$f" "$work/head/$seed/$f"; then
      echo "-- seed $seed, $f differs (first lines):"
      diff "$work/base/$seed/$f" "$work/head/$seed/$f" | head -20 | cut -c1-200 || true
    fi
  done
done
exit 1
