Last modified: 2026-12-13

# #1068: One job registry for the Tribe page and "Would you...?", and plain refusal lines

Hypothesis:
- Changes: a new registry of askable jobs in `rebuild/Sim/Minds` (label, kind, forage focus, second choice: the recipes a build may name), read by `Proposals` (Would you...?'s variants), `BandHost.View` (the DTO's job list, replacing `Builds`), `band.js` (its `KINDS` gone, menu built in a small pure module from the DTO) and `BandFrontEnd.Job`; `Answered` carries its cause (opinion at the ask, the Critical stat, the technology lacked); `Narration.AnswerLine` says "X refuses ...: cause[, remedy]".
- Affects: Would you...? offered eight jobs labelled by `BandWords.Job` ("Forage for fuel at a ground of their choosing"); now the registry's labels, plus Build with each recipe. The Tribe page loses Study (research), and the CLI its `research` job, per Jack's scope (#1069 removes them). The journal's `Answered` gains fields, so the save format and fixture change. Refusal lines were "will not work for you: they do not think enough of you" and the like.
- Stays green: ProposalTests, BandHostTests, GameHostTests (but its "water to spare" match), SaveFixtureTests after regeneration, the node suites.
- First red: a Host test comparing the Tribe DTO's jobs with Would you...?'s variants fails on the missing `Jobs` field; ProposalTests' per-Answer line tests fail on the old lines naming no cause.

Revised: no Agent tool in this session for the scout and the adversarial design review → scouted and reviewed the design by hand.
Revised: the narration's lines are present tense ("agrees", "goes") → the refusal reads "X refuses ...: cause", not the issue's "refused: because X".
Revised: an opinion shown at +0.25 beside "work takes +0.25" when it fell short at 0.249 → the line rounds the opinion down to hundredths.
Revised: `AskableJob` held its choices as a property, a record with a body beside the registry → `AskableJobs.Choices(job)`, the record left bare.
Revised: `BandViewDto.Builds` and `Technologies` → one `Jobs` list whose build carries its recipes as choices; `Technologies` went with Study's menu, the host's research path left for #1069.
Revised: the CLI's `forage` with no focus (General) was accepted → only the registry's jobs are, so `forage` needs `:food`, `:fuel` or `:materials`.
Revised: regenerating the save fixture rewrote much of the sample world beyond `Answered` (tracks, pools, trodden ground) → added only the three new null fields to each `answered` event by hand; the round-trip test passes.
Revised: `GameHostTests.The_companion_offers_give_ask...` matched "water to spare" → matches "refuses you water".
Revised: #1074, removing Study, deletes `Answer.DoesNotKnowHow`, `Proposals.KnowsHow` and their line → kept main's `KnowsHow` and its "does not know how to" line as they were, and dropped `Answered.Lacks` and its test, so #1074 deletes them cleanly.
Revised: `CommentHygieneTests` put `AskableJobs.cs` over 10% and `WorldEvent.cs` over its ratchet → cut the comments that restate the code, and `Answered`'s.
Revised: no Agent tool for the code review either → reviewed the diff by hand; no finding changed the code.
Follow-up: regenerating `sample-save.json` from `SaveFixtureTests.SampleWorld` rewrites much more than this change (tracks, pools, trodden ground on 7,41); whether main's fixture has drifted from its sample world the same way was not checked.
Follow-up: "Would you...?" now lists twenty jobs, twelve of them builds; whether the person's menu reads well that long on a phone was not checked with `shots.mjs --phone`.
Revised: #1074 merged first → merged main; took this branch's registry, DTO and CLI over main's `Builds` list and `KINDS`, dropped the Tribe page's "Knows" line with `MemberDto.Knows`, and the two asserts that no job was research, since `JobKind.Research` is gone.
