# Web tools on the issue build's runner

**Hypothesis:** #375's build skipped the web panel screenshot because its runner had no wasm-tools SDK
and CLAUDE.md named a Chrome path that exists only in a cloud container. Installing the SDK before
the build starts and naming the runner's Chrome lets a build check the page itself.

- issue-build.yml: setup-node 22 and a "Web tools" step (SDK from global.json plus wasm-tools in
  ~/.dotnet-wasm, as rebuild/Web/README.md does). It is continue-on-error; the prompt says which way it went.
- CLAUDE.md "Verify steps": the runner's Chrome is /usr/bin/google-chrome (nightly.yml's web job uses it).
- Checked here: the step's script installs in 54 s, and `DOTNET_ROOT=~/.dotnet-wasm
  rebuild/Web/tools/publish.sh <out> -p:Aot=false` from the repo root publishes with it.

Revised: resolve-conflicts' "I did not run gh" on #375 → not a missing tool (GH_TOKEN is set, the
run took 70 s); left alone.

Follow-up: proven only on main (issue-build runs from the default branch). Read the first build after
the merge that touches rebuild/Web, and check that its Web tools step passed and its PR has screenshots.
Follow-up: the NPC bench skipped on #375 needs time, not a tool: 20 seeds × 60 days probably runs past the
build's 30-minute command limit (not measured here).
