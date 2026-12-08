# Forage: one sound for each find as it lands (#871)

## Hypothesis

The forage search runs in chunks (`run` in `main.js`): each chunk's view is applied as it comes, so the finds list in
the forage drawer grows chunk by chunk. Sound today: one cue at the end of the search (`finishJob`), `forageFound`
(a rustle and a two-note chime) if anything was found, `forageNothing` if not. A job's finds come grouped by resource
with a `Count` (`ViewBuilder`, `FindDto`), so a chunk's new finds are the rise in the counts.

Plan: `cues.js` gets `forageFind` (one short cue, a knock and a note, built from `thud` and `tone`), `findsAdded(before,
after)` (the rise in counts) and `hearFinds(before, after)` (one `play` per new find, the first at once, the rest
0.11 s apart). `main.js` calls `hearFinds` right after it applies each chunk's view. Seam: `hearFinds`, tested in
`tools/finds.test.mjs` on a fake AudioContext that records when each oscillator starts (a find's cue has exactly one).

## Revised

- Revised: the end-of-search `forageFound` chime goes. The issue says the find sound plays as each find appears, "not
  at the end"; a chime at the end on top of the finds heard would say the same thing twice. `forageNothing` stays: a
  whole search that found nothing still ends on its sound (unchanged behaviour, not asked to change).
- Revised: several finds in one chunk are staggered 0.05 s apart (0.11 at first; the review noted a chunk shows in about 70 ms, so a long stagger runs into the next chunk's finds) rather than played at once, so each is heard as its
  own; the first plays at the moment the chunk shows.
- Revised: no scout or design-review sub-agents. The change is two small functions and one call; I read the files
  myself (cues.js, sound.js, main.js's run loop, ViewBuilder's finds).
- Revised: `shots.mjs --run` failed on this branch and on main alike (same publish with main's JS swapped in):
  `autosave Error: TypeInitialization_Type, Survival.Save`. Nightly's `--run` passed on 2026-12-07 at 9e0a2916;
  `git bisect` with an interpreter publish and `--shot forage-done` found ec35cf0d (#864, one memory interface).
  A scratch build that rethrew the full chain showed `NotSupportedException: The deserialization constructor for
  type KeyValuePair<AgentId,Sighting> contains parameters with null names`: `Save.Describe` (and then the
  serializer itself) worked out `IMemory`'s own members, among them `IEnumerable<KeyValuePair<AgentId,Sighting>>
  Sightings`, and the trimmed web build has no parameter names on KeyValuePair's constructor. The ticket's
  acceptance needs `--run` to pass, so I fixed it here: a resolver modifier `NoInterfaceMembers` in `Save.Options`
  gives an interface's contract no members, since a polymorphic interface is always written as the kind behind it.
  A first try that only skipped the members in `Describe` fixed the format's hash but not the save, which configures
  the same contract; the modifier covers both.
- Revised: the fix changes `Save.Format`'s hash (IMemory's line loses its members), so saves made since #864 stop
  loading. Nothing in the fixture moves (the written JSON is the same; `SaveFixtureTests` pass) and the no-migrations
  decision accepts an old save no longer loading; in the web build no save could be made since #864 anyway.
- Revised (review): `NoInterfaceMembers` clears only a polymorphic interface's members, so a plain interface-typed field
  added later still fails loudly instead of being written as `{}`. save-format.md says interfaces give only their kinds.
- Kept (review): `findsAdded` stays in cues.js beside `hearFinds`, its one caller; the fake AudioContext is copied from
  ambience.test.mjs rather than shared, two copies being tolerable, each recording a different thing.
- Known edge (review): if the last chunk ends with the host handing over a sleep job, that chunk's finds are not heard
  (`after.kind` is no longer gather). The end-of-search cue had the same blind spot before.

## Checks

- `node --test rebuild/Web/tools/*.test.mjs`: 174 pass (finds.test.mjs red first, 5 failures, before cues.js changed).
- `SaveTests.TheFormat_DescribesAnInterfaceByItsKinds_NotItsMembers`: red without the Save.cs change, green with it.
- Fast suites: Sim.Tests 3114 passed, Host.Tests 146 passed.
- AOT publish, `shots.mjs --run` and `--shot forage-done`: both pass (run reaches save and load, minute 77).

## Follow-ups

- The find cue is heard only in a browser; nobody has listened to it. Jack tunes sounds by ear (the issue's
  out-of-scope per-kind sounds come with that).
