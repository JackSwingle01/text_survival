# Weight: thuds, the walker's bob and steps (#872)

## Hypothesis

Today (scouted by hand, then a design review agent): the take and put cues are fixed thuds played at the press
(`cues.js`, `KIND_CUE`); the walker bobs `|sin(now/80)| * 2` px whatever the pack holds (`map.js`); every footstep is
one thud plus a crunch whatever the ground (`CUES.step`, timed 480-580 ms in `ambience.js`). The view carries pack kg
and capacity (`PackDto`) and each known tile's snow (`SurfaceDto.SnowCm`, left out at 0), so no new field has to
cross the boundary for the bob and the steps. The kg a take or put moves is not in the view at the press (variants
carry only labels; a pile's kg is not in the view), but the pack's weight before and after is.

Plan: pure `thudOf(kg)` (cues.js), `bobOf(fill)` (body-fx.js), `groundUnder(v)` and `stepOf(ground)` (ambience.js),
each node-tested; map.js, ambience.js and main.js wire them.

## Revised

- Revised: the weighted thud sounds when the take or put lands (the job finishes), weighed by how much the pack's
  weight changed; the press itself ticks. Reason: the kg moved is known only then without a new DTO field, and the
  thud lining up with the pack bar's change reads as the weight arriving. Cost: a take paced over ~1 s ticks at the
  press and thuds at its end. Decided unattended; Jack can ask for a `Kg` on the verb instead.
- Revised (design review): a finished take or put that moved nothing measurable still thuds, at a pebble's weight; a
  refused or interrupted one that moved nothing does not. The fire popup's feed stays silent here (its own sound).
- Revised (design review): the bob keeps a running phase so a change in its period never jumps the sprite, and an
  empty pack bobs exactly as before (rate 80 ms per radian, 2 px).
- Revised (design review): the footsteps slow with the bob, so the two stay in step.
- Revised: the ground is read at the player's tile in the view (`view.place`), which leads the drawn walker by up to
  a chunk; good enough for a sound that changes only when the snow does.
- Revised: snow underfoot from `GROUND.patchyCm` (5 cm, where the map draws patches); below that, earth. Ice and mud
  are left as earth: the issue names only snow and earth.

## Follow-ups
- Node suites (`node --test rebuild/Web/tools/*.test.mjs`): 195 pass, the new thud, bob, step and landing tests among
  them.
- Follow-up: `shots.mjs --run` fails on this branch and on main's JS alike, at the save: `TypeInitialization_Type,
  Survival.Save` in the published (interpreter) build; the run's output is identical on both. Open PR #883 says it
  fixes web saving. Re-run `--run` once that merges.
- Follow-up: `shots.mjs --steady`: every verdict printed is identical to main's and none is red; both then stalled
  after `844x390 fight` (run side by side) and were stopped at 25 minutes.
- Not shown: the bob and the sounds are motion and audio, which a screenshot cannot show; the node tests are the
  evidence. Listen with `?scenario=fed-pack` and a walk.
- Review: dropped an unused `pan` from the weighed thud.
