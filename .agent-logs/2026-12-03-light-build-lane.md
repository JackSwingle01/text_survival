# Light build lane: `light` issues built on Sonnet with a short loop

Hypothesis:
- Changes: `issue-build.yml` reads a `light` label when a build starts and runs a second Claude step
  (Implement light: Sonnet, a short prompt, no mp:implement, no sub-agents, 90 min) in place of
  Implement. A Result step gives the later steps one name for whichever ran. Report hands a light
  build that answers too_big, fails or times out (with nothing pushed) back to the queue without
  `light`, so the next run builds it on Opus. `issue-triage.yml` answers a `light` boolean with ready
  and adds the label. `try_build_step.sh` takes the step to try.
- Affects: only issues carrying `light`; every other build takes the same path as before, through
  the Result step's outputs instead of Implement's.
- Stays green: the claim, the branch, the PR fallback, the usage stop and the escalation all stay;
  CI and the Claude review gate light PRs as any other.
- Check: YAML parses; `try_build_step.sh implement_light` answers built; the rest runs only from main,
  so the first light build after the merge is watched.

Revised: Jack chose (decision card, 2026-12-03) that triage applies `light` itself, with escalation to
Opus once.
Revised: escalation is once: triage won't add `light` again to an issue with a "Handed to the full
build" comment from the workflow.
Revised: escalation needs the branch unpushed (checked with the job's token: the build's may have
expired); a light build that pushed and then failed is parked as before, because the queue skips an
issue with a branch.
Revised: Jack's rule (2026-12-03): every PR uses mp:pr's format. The light prompt calls mp:pr by name,
and CLAUDE.md says so for every PR.
Revised: actionlint was not available here, so the workflows were checked by parsing and by reading.

Follow-up: a run waits for its slowest build, so a light build paired with an Opus one saves plan
usage but not queue time. Worth a look if the queue backs up.
Follow-up: the Web tools step still installs for light builds (about two minutes); the light prompt
doesn't mention it. Skip it for light if page changes never turn out light.
