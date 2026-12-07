# #773: An injury shows itself: a flash, a sound, and its cause on the Body tab

Hypothesis:
- Changes: Sim `Injury` (gains `By` cause and `Dealt` minute), `DamageResult` (the blow's injury), `Injured` event (gains Kind, Site, By), `Body.Injure` and `Combat.Hurt` (stamp and emit them), `Traversal` (a cause per accident pool: "a fall on rock"...), `Frostbite` (cause "the cold"), Narration's Injured line; Web `BodyDto.Injuries` (strings to InjuryDto with text, cause, dealt), main.js (Body tab and Injuries panel show cause and mark fresh injuries, Body sheet button marked, red edge flash, `hurt` cue), cues.js, style.css, Scenarios + shots.mjs states; save fixture.
- Affects: the journal's "You hurt your left arm." line; every travel injury's cause, so a death by a fall now names the pool's cause ("a fall on rock") instead of "a fall"; save format (Injury and Injured gain fields).
- Stays green: TravelTests, InjuryTests, BodyTests, CombatTests, MemoryTests, GameHostTests, SaveFixtureTests, node suites.
- First red: TravelTests.ACrossingsInjury_CarriesItsCause fails on Injured having no By.

Revised (review): a pool named after where a fall lands ("a turned ankle") would name arm injuries → causes named by what happened: a stumble, a fall on sharp rock, a slip on ice, a fall on rock, a hard fall, a wrench.
Revised (review): the review asked for the causes' words in names.json → kept beside the pools in Travel as `Cause` constants, as `Make.Slip`, `BodySurvival.TheCold` and the old `Travel.Fall` already were; names.json is keyed by enums and the pools are strings.
Revised (review): a blow clothing takes whole leaves an injury the body never holds → `DamageResult.Injury` is set only when the region holds it; the event's Kind and Site are null then and the journal keeps "You hurt your X".
Revised (review): the page's seen marks are world minutes, so a new game after a long run would hide new injuries → the marks reset (null) on a new game, a load, Continue and a scenario's first view; `hurtNews` in util.js is pure and node-tested.
Revised (review): a killing blow would flash over the death screen → no flash unless the view's outcome is surviving.
Revised (review): frostbite stamped with a minute → not done: Frostbite.Apply has no clock, and frostbite creeps in over hours rather than landing; it gets its cause ("the cold") but no Dealt, so it neither flashes nor is marked new.
Revised: the ticket's "Bruise · left hand · fell on rock" joins facts with `·`, which ui-rules forbid → the Body tab shows the wound line (kind and site) with the cause on its own muted line under it.
Revised: Kind and Site on `Injured` let the journal line say the injury whole → "A cut on your left upper arm, from a fall on rock." replaces "You hurt your left arm."
Revised: a new injury is known by `Injury.Dealt` (the minute its blow landed), not by matching text, which changes as a wound is dressed or festers → BodyDto.Injuries became InjuryDto(Text, Cause, Dealt).
Revised: the acceptance test was written after the change it checks, not red first → it asserts on the event and on the body's injury, and the GameHost test drives the same fall through the page's boundary.
Revised: SampleWorld had no injury with a cause, so the fixture did not move → its knife cut is dealt with a cause and landed at a minute; the fixture gains By and Dealt.
Revised: CommentHygieneTests put Body.cs, Injuries.cs and Names.cs over the 10% comment limit → dropped the comments the names already say (Injury.By, Names.Injury, DamageResult.Landed).
Revised (review): `DamageResult.Landed` read as a query but stamped the injury → renamed `StampLanded`.
Revised (review): the side panel's injury stayed marked on the render that opened the Body tab, and its fresh padding moved the text when the mark cleared → the opening's mark is taken in openDrawer before the render, and the panel's mark is a background only.
Revised (review): `bodyFresh` restated the freshness test → it asks `isFreshHurt` of each injury.
Revised (review): Narration's `Hurt` shared a word with the cue, `S.hurt` and `hurtFlash` → `InjuredLine`.
Revised (review): the review suggested moving the causes into accidents.json and building the event outside DamageResult → kept (see the names.json line above; one builder serves Body.Injure and Combat.Hurt alike).
Follow-up: frostbite neither flashes nor is marked new, since Frostbite.Apply has no clock; Jack may want the Frostbitten moment (skin breaks) to flash, which would put a minute on the frostbite injury when the event fires.
Follow-up: a fight that lands an injury while the Body drawer is open (the combat grid hides the drawer) counts it as seen.
