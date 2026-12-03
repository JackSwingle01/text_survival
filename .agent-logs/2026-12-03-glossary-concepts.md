# Glossary entries for concepts the code uses (#514)

Hypothesis: five concepts lack entries (Desperation and injury chance, light phases, Wet, the companion); the issue's content rows (fire pit, mound pit, stone ring, Eased, Nourished) get none, per #525.

Read `Needs.Desperation` and `HuntPays`, `Weather.LightPhaseAt` and `Npc.Companion` and wrote entries to match.

Decision: the light phases are one "Light phase" entry after Light, with the five phases inline, not five entries. `DaylightLevel` and `DimLevel` left as code names.

Revised: Dusk and Last light split at 0.5 dim after noon; Dawn is any dim time before noon; Night is below the dark threshold. Entry says so.

Checks: docs only, no code changed, no tests run.
