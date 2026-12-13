Last modified: 2026-12-13

# A talk the other person walks out of ends, and says how long it lasted (#1075)

## Hypothesis

`Talking.Talked` re-runs the start's refusal each minute and returns `Talking.NoOneToTalkTo`, a `StopReason.Stopped`,
so `Sim.OutcomeOf` makes the player's step `Interrupted` and the CLI prints `Talk: interrupted after 6 min: no one to
talk to` (seed 7, `do Talk`: Hesk puts down sticks and leaves). Nothing in any mind reads the stop's kind, so turning it
`Finished` changes only how the step is told. The other's minutes are lived by `Scheduler.Minute` before the player's,
so the minute the other is found gone was not shared: minutes shared = minutes the talk lived before that one.

Plan: `Doing.Lived`, the minutes an activity has lived, counted in `Sim.Live`; the talk's minute hook, finding the
other gone, emits `TalkEnded(Who, With, Minutes, Why)` with `Why` Left or FellAsleep, and stops with
`StopReason.Finished("<name> left" | "<name> fell asleep")`. `Narration` tells the player's own: "You talked with Hesk
for 5 minutes; Hesk left." The page shows it through `Words.Log` with an icon. Seam: `Sim.Start` and `Sim.Live` on the
company tests' strip, the other moved or put asleep by hand between minutes.

Revised: scouted and designed inline rather than with sub-agents: the change is one activity's minute hook, one event,
one line and one counter, and every reader of the stop reason was found by grep (no mind reads `StopKind`).

Revised: the issue's example counts the minute the talk ended in ("talked ... for 6 minutes" for `after 6 min`). That
minute was lived alone and filled no company, so the line counts the minutes shared, and the tests read "ends at N
minutes" as: N shared minutes, the talk stopping in the minute after. The CLI's own `finished after N+1 min` stays the
clock's count.

Revised: `Doing.Lived` is saved, so the save format changes and the fixture is regenerated: an NPC loaded mid-talk
still counts the minutes it had shared.

Revised: the Live-level seam rather than a whole `Sim.Step`: within one Step nothing can move the other person on a
chosen minute without leaning on its mind's choices.

Revised: the event's count is `MinutesShared`, not `Minutes`, and it has no comment: `WorldEvent.cs` is on the comment
ratchet at 20% and the parenthetical allowance, and the name says what the comment did.

Revised: the page was not screenshotted. The CLI is a front end over `GameHost`, the host the page reads, so the
CLI's `finished` outcome and its log line are the page's; `Words.Icon` gives the line `ui/together`, and the host and
node suites pass.

## Verify

`--seed 7 "do Talk"`, before:

    [day 1 09:01] Hesk puts down 3 sticks.
    Talk: interrupted after 6 min: no one to talk to

after:

    [day 1 09:01] Hesk puts down 3 sticks.
    [day 1 09:06] You talked with Hesk for 5 minutes; Hesk left.
    Talk: finished after 6 min: Hesk left

Fast suite 3361 passed; Host.Tests 201 passed; node suites 246 passed.

## Review

Revised: `TalkEnded` is left out of tile journals (`Journal.Files`): otherwise a talk cut short at camp came back in the
morning receipt, "Hesk talked with you for 4 minutes; you fell asleep", and took a journal slot.

Revised: a partner who died is told as `TalkEnd.Died`, "Hesk died", not "left".

Revised: the words for how a talk ended moved from `Talking` to `Narration.Ended`, the one place player words live.

Kept: the line counts shared minutes, though the CLI's step line counts the clock's (5 against 6 on seed 7); the minute
the other was gone filled no company. Kept `Doing.Lived` on every `Doing`, saved, so a load mid-talk counts right.

## Follow-ups

- The page was not screenshotted; a talk ending has no `shots.mjs` state. The line reaches the page through the same
  `GameHost` log the CLI prints.
