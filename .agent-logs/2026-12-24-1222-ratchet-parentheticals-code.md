# #1222: Ratchet: parentheticals-code, ten files

Hypothesis:
- Changes: comments in the ten listed files, a name where an aside shows it is wrong, and `.github/parentheticals-allowed.txt` via `./run lint --fix`
- Affects: no behaviour; `cleanup_proof.py` classes the comments as `comments`, and any rename as `refactor`
- Stays green: fast suite, web node suites
- First red: none, nothing behaves differently so no test can fail first

Revised: a scout, a design review and tdd seams have nothing to look at in a comment change → skipped; the facts each comment states were checked in the code, and the proof and the closing review stand in
Revised: two asides marked a cause in the code, not a copy → `Body.Heal`'s `days`, which needed "NormalDayHealingHours", is now `normalDays`, and `EveryActivity_HasEveryFacet`'s `person`, a second name for `types` its comment excused, is gone. They have their own commit, so the comment commit keeps the byte-identical proof
Revised: five comments were stale or untrue, found while checking their asides → `Priorities.OfBody` said the fire's fuel is a player alert, but the UI design has no fire alert; `DeprivationTests` said tiredness has an energy store; `Body.TargetRegion` said a target names nothing on the body, where the code asks for a region; `StationTests` called `Ground.Underfoot` the class's snow; `Body.Damage` was called the one way anything kills, but `Injuries` names a death too
Revised: `cleanup_proof.py` over the whole branch with `--chrome` ran past 30 minutes and was stopped → proved each commit with its own class: the comments commit against `origin/main`, and the rename commit, C# only, against the comments commit
Revised (review): the earlier line on stale comments was wrong about `StationTests`: `Ground.Underfoot` is the ground class's one surface → the comment says so again
Revised (review): `FoodTests`' ratio under ten lost the reason for its bound with the aside → the reason sits at the assertion
Revised (review): the new comments on `Body`'s baseline man, `Priorities.OfBody` and the terrain tests' `PARTS` claimed too much → narrowed to what the code does
Revised (review): "(90F)" marked an unnamed number in the warmth bar → it is a local constant, and its comment is gone
Revised (review): the comment on `FoodPriority` explained `targetFatKg` → the parameter is `fatUsedToKg`, as `Mind.FatUsedToKg` has it
Revised (review): an animal's healing days carry no normal-day condition → `Body.Heal`'s overload with its own healing keeps `days`
