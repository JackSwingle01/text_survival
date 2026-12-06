# #699: Animals at the snare line

Hypothesis:
- Changes: Snares (a Broken state, the animal's meeting with a snare in Snares.Minute, Snares.Taken for a thief), Fauna.FeedMinute (calls Snares.Taken), SnareChecked/narration (a broken snare found), new SnareBroken event, Conditions' Snared comment.
- Affects: a held catch eaten by an animal today leaves the snare holding the eaten carcass, set and harmless; no animal agent on a snared tile is ever caught or breaks it; Check finds only set, empty or a catch.
- Stays green: SnareTests, SmallGameTests, SaveTests (fixture: Broken is written only when true), WhereThingsGoTests, ArchitectureTests, NarrationTests.
- First red: SnareTests.AnAnimalTakingTheCatch_BreaksTheSnare fails on the snare still set after a fox has eaten from its catch.
Revised (review): a roll only on arrival (LastLeft) never catches a fox placed or resting on the tile, and the spec says "on a snared tile" → each animal on a set snare's tile rolls each minute, at a low rate.
Revised (review): extra draws on the "snares" stream would shift every ambient catch after an animal passes → the meeting rolls on a per-agent stream, world.Rng("snared", agent.Id).
Revised (review): the spec keeps "broken" in the setter's memory → SnareFound.Broken; checking a broken snare removes it and remembers it broken (tile sheet "Broken").
Revised (review): clearing Held on a break would lose what was taken → Held stays; Holding() ignores a broken snare, so the remains are open to people, and the check names them.
Revised (review): flying animals would empty snare lines as they pass a tile a minute → an animal that flies (Scavenging.Flies, read from its flight speed, not its species) is not met by a ground snare; it can still steal a catch.
Revised (review): body weight in one path and species weight in the other would let the two rules disagree → both read Holds(kind, species), the species' weight against the hold.
Revised: the chance a passing animal meets the snare is MeetPct × min(1, weight / hold) per minute on the tile, MeetPct tuned by eye (not a spec number) → a grazing herd over the hold may trample a snare in an hour or two; logged as my call.
Revised: a caught animal's Killed event has By: null, so the setter is not told "you kill a fox" while away; the carcass's Cause names the snare and its setter.
Revised: the tests of animals at the snare drive Snares.Minute directly (the snare system's minute, internal to Sim.Tests), so the animal stays on the tile; stepping the world lets it walk off.
Revised: SaveFixtureTests stayed green (Broken is written only when true) → extended SampleWorld with a broken snare and a remembered broken one so the fixture covers both, and regenerated it.
Revised: CommentHygieneTests failed on Snares.cs (13%, limit 10%) and WorldEvent.cs (21%, ceiling 20%) → cut the new comments to one line each.
Follow-up: in a probe (4 seeds × 6 days, ~470 unchecked snares each), no animal agent was caught: foxes are few, and theft (bears, hyenas, cave bears) broke most catches left lying. MeetPct and how long catches lie are tuning for Jack to judge with a playtest.
Follow-up: the page's tile sheet shows "Broken" for a remembered broken snare; no scenario reaches that state, so no screenshot. A sheet scenario with a broken snare would let an agent check it.
Revised (review): the meeting also skips an animal lying up, dead, or in a fight, which the log did not say → kept: a resting animal is not on the move about the tile, and a fight holds its fighters; logged here.
Revised (review): SnareChecked's comment sat on SnareBroken, and Check negated Release's "gone" twice → moved the comment, computed UsedUp once.
