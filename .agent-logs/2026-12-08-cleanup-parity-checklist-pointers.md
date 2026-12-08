# Cleanup: the parity checklist points at the tests and types that exist

## Hypothesis

The feature-parity checklist is the live tracker for the Phase 5 gate, and its rebuild columns name
the test or member that covers each row. Since #747 last checked them, the herd tests became
`AnimalTests` and #880 merged the minds into one `Mind`, so eleven rows name `HerdTests`, and
`HerdMind` and `PersonMind`, which no longer exist. Three more pointers had drifted:
`Knowledge.SearchHours` (now `Memory.SearchHours`), `Populate.cs` (now `Population.Populate`) and
`FocusGain` 1.3 (now `Work.InFocusFindsFactor`, named without copying its number). The SimReplay
README says the colours are read off an `AnimalMind`; `SimReplayRecorder.Doing` reads a `Mind`.
Repointing them changes no code.

Found by a scan of every backticked name in the live docs against the words in `rebuild/`, then each
hit checked by hand. The old game's names in the checklist's second column, and the old tools
under `tools/`, are meant to name the old code and stay.

Proof class: docs.

## Revisions

- Revised: the fear row said fear was "not yet built for people", with herds holding it. Since #905
  every mind keeps a fear, so the row now says what is still not built: fear as an effect on a body.

## Left alone

- Dated reports and plans (`2026-11-21-architecture-audit.md`, `2026-11-20-short-loop-plan.md`,
  `2026-11-21-body-review.md`, `2026-11-21-combat-survey.md`): records of their day, not trackers.
- The checklist's 2026-11-20 snapshot table (`Agent.cs` `Knowledge`): a snapshot, labelled as one.
- Members only tests call: `Fauna.HuntSource` and `Fauna.PileOrCacheSource` are built only from
  public reads (`HuntAt`, `Hunting`, `StoreAt`), not private state as earlier runs judged, so they can
  move to `TestKit` without widening anything.

## Follow-ups

- Follow-up: move `Fauna.HuntSource` and `Fauna.PileOrCacheSource` to `TestKit`.
