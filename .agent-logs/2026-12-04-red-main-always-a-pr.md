# Red main always comes back as a PR

Hypothesis: #705 (main's `rebuild quick` red on the hyena kill-chain test) sat parked `needs-user` for
8.5 hours while the build queue held everything back, because triage marks a `main-red` issue ready only
for a "small, obvious fix". The build agent can diagnose and fix a red main as well as a person can start
to; what Jack wants back is a PR with a proposed fix, not an issue to drive. So: triage never parks a
`main-red` issue (marks it ready with no Sonnet call); the build always opens a PR, a draft when the fix is
a judgement call (behaviour change, choosing between two PRs' intents, a test's setup), naming the culprit
merge and the fix not taken; the blocker agent reports a red main at the top of its list from the first
scan and, after two hours with no PR and no agent running, dispatches the build (or triage).

Revised: build agent or blocker agent fixes it → split: build fixes, blocker reports and restarts a stalled one
Revised: rules for the red build in the prompt's `format()` → in a Lane step output (multi-line text in an expression is fragile)

Follow-up: proven only on main (the workflows run from the default branch); read the first red main's run after the merge.
