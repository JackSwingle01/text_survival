# The cleanup agent

Hypothesis:
- Changes: a workflow (`cleanup.yml`) that opens one behaviour-free cleanup PR at a time, a proof script
  (`cleanup_proof.py`, `same_syntax.mjs`) that sorts a branch into docs, comments or refactor and proves it,
  a world fingerprint (`rebuild/Tools/Fingerprint`), a brief script, `arch-review` trusted by the queue.
- Affects: no game code. CI runs the proof's no-build tests; actionlint reads the new workflow.
- Check: the fingerprint is deterministic and catches a one-number change; the comments proof passes a
  comment edit and fails a code edit; a dead-code delete passes as a refactor; a forbidden path is rejected.

Revised: a hand review of main (c3ace87) came first. Grepping for smells was mostly noise (44 `?? 0` hits,
nearly all correct), so the agent reads code against the docs rather than matching patterns.
Revised: Jack set the shape (2026-12-03): the whole codebase fresh each run, the single highest-impact
problem, one concept per PR with no size cap, the web page in scope, never a behaviour change.
Revised: same source built twice gave different Sim.dll bytes. Two causes: the commit hash in the
informational version (`IncludeSourceRevisionInInformationalVersion=false`) and stale incremental output
(`--no-incremental`). With both, a comment-only change gives a byte-identical assembly.
Revised: the brief first listed files changed in the last 7 days as rewrite-only-by-issue; that was 2,200
files, nearly the whole repo, so it went (Jack: don't depend on what merged).
Revised: the workflow judges the branch with main's copy of the proof (git archive), and the proof
rejects any change under `.github/` or the fingerprint tool, so a branch can't loosen its own check.
Revised: shots.mjs --all --phone took 31 min for 225 shots; the proof splits the 45 states across 4 Chromes
(shots.mjs picks a random port per process).
Revised: pixel identity fails as a proof. Two runs of one build differed in 13 of 78 shots (flames drawn with
Math.random), and with `--still` (reduced motion) and main shot twice, still about a third (the map and drawers
settle at their own pace). A page refactor is held to its node suites and to shots.mjs finding nothing new
(main already fails the phone layout on sore-body, teas-pack and frostbite), and Jack reviews it.
Revised: Jack wants every PR in the mp:pr format and babysat until green (2026-12-03): the agent installs the
mp plugin and writes bodies with mp:pr. Babysitting meant this PR, not the agent's (Jack): the agent's
babysit mode came out again; it checks hourly and opens the next PR once the last merges or closes.
Revised: Jack: one issue or one PR a run, not up to three issues. The top problem is the run's PR when its fix
changes no behaviour, else its one `arch-review` issue; while such an issue is open, a run only looks for a PR.
Checked: fingerprint 22 s for 4 seeds × 2 days, same hash across processes; DrinkMinutes 2 → 3 changes it.
Comment in Work.cs plus map.js stripped of comments: class comments. Deleting `Map.IsBlocking`: class
refactor, fingerprint same. `cleanup_proof_test.py` 5 passed.
Follow-up: the workflow runs for real only from main (Claude app tokens): read its first run after merge.
