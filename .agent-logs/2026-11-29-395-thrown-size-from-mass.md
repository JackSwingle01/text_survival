# #395: Thrown weapons find small targets by their size

## Hypothesis

`IsSmall` is read in four places: `Combat.ThrownChance` (×0.66 "Small target" term in `ThrownOdds`),
`Clues.RangesNear` (small game counts as everywhere), `SpeciesStats.IsSkittish` (a small scavenger
flees like prey), and the load check `HerdBehaviorProblem` (small scavenger = Opportunist, small
non-scavenger = Prey). The flag is true for Hare (3 kg), Fox (6 kg), Raven (1.2 kg); the next lightest
species is the wolf (45 kg).

Plan: `ThrownOdds` takes the target's mass and scales by `(kg / person's kg)^(2/3)` in a "Target size"
term (no clamp of its own: the total stays held at 5–95%). The person's mass is the Human row's
`weightKg` (68, which `BodyState.BaselineHuman` is built at), so a person-sized target keeps today's
odds exactly. The throw reads the target's live body mass (`BodyOf(...).WeightKg`), so a big or
starved member of a species differs a little from its average. The other three reads use one mass
threshold, `SpeciesStats.SmallGameKg = 20`, against the species row's `weightKg`: the same three species
fall under it, so their behaviour is unchanged.

Expected numbers at 3 m with a 0.70 / 20 m spear (0.595 before size): hare ×0.125 → 0.074,
fox ×0.198 → 0.118, wolf ×0.80 → 0.475, mammoth ×17.5 → held at 0.95. Hares and foxes get harder than
today's 0.39; NPCs (PersonThrowMinPct) will throw at them less. That is what the ticket asks.

Revised: no separate scout sub-agent; the blast radius is four reads found by one grep, scouted inline.
Revised: the tests were written before the code but never run red: they could not compile until `ThrownOdds` took a mass.
Revised: no separate design-review sub-agent; the change is four reads and one formula the ticket gives exactly. The code review below is the independent read.
Revised: `CombatReachTests`' stone case threw at a bison; at 600 kg the size term holds it at 95%, which no longer shows the stone's own range and accuracy, so it throws at a wolf now.
Revised: `OddsTests.ThrowOdds_*` keeps the old numbers at a person's mass only, and checks the sheet adds up for a hare, a wolf and a mammoth too.
Revised: `CommentHygieneTests` holds Species.cs at 10% comments; `SmallGameKg` carries no comment (its uses say what it is).

Fast suite (`Category!=Slow`): 2317 run, one failure (comment hygiene, fixed above); after the review fixes 2315 pass, 2 skipped. Web Host.Tests: 51 pass.

Follow-up: no screen shows a throw's odds sheet today (`ThrownOdds` is read only by tests and `ThrownAccuracy`); the readout criterion is checked against the sheet itself, as `OddsTests` does.
Follow-up: NPCs throw only at `PersonThrowMinPct` or better; a hare is now about 7% at 3 m with a spear, so people will rarely throw at small game. Balance, if it matters, belongs to the hunt/forecast tickets.
Revised (review): the person's mass is `Body.BaselineWeightKg`, the one the other size scalings divide by, not a second copy read from the Human row (both are 68). `TargetSizeFactor` names `Body.SizeFactor` as its length-scale sibling.
Revised (review): `CombatGoldenTests` lost its 0.3927 small-target case (×0.66 is gone); its 18 m floor case now throws at a 3 kg hare, which lands on the same 5%.
Revised (review): 20 kg for `SmallGameKg` is a chosen cut, not a measured one: any value between the fox (6 kg) and the wolf (45 kg) sorts today's species the same way.
