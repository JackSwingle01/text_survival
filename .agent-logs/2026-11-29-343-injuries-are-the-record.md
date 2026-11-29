# #343: Injuries are the record

Hypothesis:
- Changes: Body.cs (Tissue.Condition derived; Region holds Injuries; Wound records an Injury per blow; Heal lays its amount onto injuries), Fauna.Mend (same, flat pace), Tune/Fights.cs set-up, Web ViewBuilder + Cli status (injury names), save fixture.
- Affects: damage resolution (Take reads the derived condition), Body.Heal (worst region first, skin→muscle→bone→organs, damage units scaled by toughness×size), Fauna.Mend (flat 0.0002 condition a minute on every tissue, destroyed organs skipped), BodyTiers.IsWhole (exactly-1 shortcut), save shape of Tissue. Bleeding stays an effect; nothing else stores condition. No body screen lists wounds today (scout): ViewBuilder shows capacities and vitality only.
- Stays green: CombatGoldenTests, CombatTests, BodyTests, SurvivalTests, HerdTests, the fast suite; save fixture after regeneration.
- First red: new InjuryTests fail to compile on missing Region.Injuries / InjuryKind.
Revised (review): Wound read region.Condition before the injury was on the region → the blow's injury goes on the region at its first loss and each loss updates that tissue's cached sum at once.
Revised (review): 1 − Σdamage leaves ulp residues where today gives exactly 0 → derived condition snaps to 0 within 1e-12; healing zeroes a tissue's damage within 1e-12 of its total and drops spent entries; the recorded table checks conditions at 1e-12 and destroyed/whole exactly (not bit-exact: the sum is a different float expression from today's running subtraction).
Revised (review): targeted blows draw no numbers, so a peeked rng gave repeat sites → the site's peek mixes in the region's index and injury count; the shared stream is still not advanced.
Revised (review): Bleed aimed at a region would have become an internal injury of skin → throws; Poison maps to internal.
Revised (review): per-tissue recount in per-minute mending → recount only the tissue changed, index loops, no LINQ.
Revised: internal harm (starvation, thirst, cold) lands each minute → it merges into the region's one internal injury, made at its first internal harm.
Revised: no body screen lists wounds today → injury names go into the web body panel's DTO and the CLI status as a list.
Revised: crafting's outcome effect was already a record named Injury → renamed SelfInjury, so Injury is the body's record (GLOSSARY).
Revised: parity table (Fixtures/injury-parity.txt, 377 lines from main) → passes with conditions and severities at 1e-12; regions, effect kinds, mended and alive exact; one bone main left at 5.6e-17 reads 0 (destroyed in arithmetic), every later line agrees.
