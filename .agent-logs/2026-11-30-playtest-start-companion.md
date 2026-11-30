# Playtest 2026-11-30 (second notes): start screen, autosave, a companion

Ask (Jack, playtest voice notes 2026-11-30; defaults agreed in the session): the third of three PRs (#478, #480).
"every time on a new game... it does seem that I am on the same seed, and there's also no save persistence... maybe
we need a start screen or like a new game where I can click new game, load game"; "why we wouldn't just load on start
and maybe do some more frequent saves in the browser"; "no NPCs in the rebuild yet. Might be a nice thing to add back
the one NPC that you started with in the old game"; "having the NPC at camp really makes the game feel more alive".
Agreed: Continue / New game on load, a random seed unless the URL sets ?seed; one autosave slot after every finished
job beside the manual saves; one NPC at the camp at the start, drawn on the map and named; no talk or trade.

Scout (existing behaviour):
- main.js start() always runs client.newGame(+seed ?? 1), then a ?scenario; nothing is loaded. saves.js keeps one
  IndexedDB key, slot1 ({bytes, meta, savedAt}). GameHost.Save refuses while a job is under way.
- tools/shots.mjs always passes ?seed (and sometimes ?scenario or ?log) and waits on window.ui.ready, then reads
  S.view at once; its states share one Chrome profile, and `remembered` saves to slot1.
- World.New makes the player at the camp; Npc.Spawn(world, tile, camp) makes a person NPC (no name). Spawning in
  World.New would shift animal ids and rng streams, change every seeded populated-world test, the gates, the NPC bench
  and the observer. People have no names in the rebuild; a person reads "a person".
- The map shows other agents as SightingDto (icon "npc/male_0", count, minute), no name.

Hypothesis (design):
- Npc.Companion(world): Npc.Spawn at the player's camp, named from a list in content (people.json), picked on the
  person's Birth stream; NpcMind.Name (a save change: the fixture is regenerated, SampleWorld names its NPC). World.New
  is untouched; GameHost.NewGame calls it, so the page's new games have a companion and the Sim's tests, gates, benches,
  the CLI and the observer do not.
- A person with a name is called by it: the here list (LocationFeatures) and the map's sighting (SightingDto.Name).
- The opening line names who made it to the camp with you.
- The page: with ?seed or ?scenario it starts at once as today; otherwise a start veil offers Continue (the newer of
  the autosave and the manual save, with its meta) and New game (a random seed). window.ui.ready resolves once a game
  exists. Autosave (saves.js key 'auto') after each finished job, not while a fight is on or the run is over.

Revised (design review): the companion spawned only by the host would leave the CLI playing another game, and the
opening line describing a Sim fact → World.Start(seed) is World.New and Npc.Companion; the host and the CLI start
there, and tests, benches and the observer keep World.New.
Revised (design review): NpcMind.Name would be stored state and a save change → Npc.Name is picked from the person's
birth stream (World.Birth, never saved), so every person is named and the format does not change.
Revised (design review): the companion shares the camp's fire and pile (NpcMind.Camp), as the old game's ally did;
said in the PR, not decided here.
Revised (design review): an autosave after `finally` could race the next click into GameHost.Save → it runs inside
the job's try, after finishJob, only between jobs, outside a fight and while the run goes on; a failure is quiet.
Revised (design review): Continue on a save from an older build only toasted → it tries the other slot, then keeps
the start screen up with New game and a download; New game clears the autosave; the end screen's load is Continue.
Revised: a person was "a person" everywhere → Cause.Describe names them, so causes and journal lines read "Rok";
KillChainTests and an observer test read the name now.
Revised: World.New's first look around came before the companion existed → World.Start looks again.
Follow-up: whether the companion should share the camp's pile and fire is Jack's call; today it does.
Revised: people.json would be a new content file for one list → names.json gains a People table (not an enum's),
read in key order, with its own note in the header.
Revised: GameHost.NewGame starts with World.Start, so every ?scenario (fight, winter, dead...) now has the companion
at camp too; the scenario screenshots and the Host tests run with one more person.
Revised (review): both start-of-run looks around (player and companion) sit in World.Start; the saves are read once
newest first; a failed load names the save's build; a refused job writes no autosave; doc comments back on their own
code (NpcTests, util.js); no empty catch.
Revised: the fast suite found the NPC's file may not read Content (WhereThingsGoTests) → the name is Names.Person,
with the words; narration of a person reads their name ("Rok lights a fire"), and NarrationTests reads it too.
