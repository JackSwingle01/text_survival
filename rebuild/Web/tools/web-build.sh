#!/usr/bin/env bash
# Publishes the web page to web-out/wwwroot, run from the repo root on a machine with no .NET: installs the SDK
# global.json names and the wasm-tools workload into WASM_SDK_DIR (default ~/.dotnet-wasm) unless they are there,
# then runs publish.sh with any arguments given (-p:Aot=false for the interpreter build). The deploy, CI's web
# build check and the nightly web job run it. setup-dotnet's SDK is root's, and installing a workload into it would
# need sudo. The install takes about a minute; a cache of the folder, 1.7 GB, restores no faster.
set -euo pipefail
root="${WASM_SDK_DIR:-$HOME/.dotnet-wasm}"
export DOTNET_ROOT="$root" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
sdk="$(sed -n 's/.*"version": *"\([^"]*\)".*/\1/p' global.json)"
if ! "$root/dotnet" --list-sdks 2>/dev/null | grep -q "^$sdk "; then
  curl -sSL https://dot.net/v1/dotnet-install.sh -o "${TMPDIR:-/tmp}/dotnet-install.sh"
  bash "${TMPDIR:-/tmp}/dotnet-install.sh" --version "$sdk" --install-dir "$root"
fi
if ! "$root/dotnet" workload list 2>/dev/null | grep -q '^ *wasm-tools '; then
  "$root/dotnet" workload install wasm-tools
fi
bash rebuild/Web/tools/publish.sh "$PWD/web-out" "$@"
