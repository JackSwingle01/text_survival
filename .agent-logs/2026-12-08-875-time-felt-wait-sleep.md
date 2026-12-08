# #875: Time felt during Wait and Sleep: the sky sweeps, sleep darkens and muffles

Hypothesis:
- Changes: a new pure `sky.js` (the light from the clock: night, dusk and dawn alphas; and the light at a played minute between two views' keys), `map.js` (keys the light by the view's minute and reads it at the played minute; the sleep dark eased each frame over the blink's overlay), `body-feel.js` (asleep as a feeling: the muffle at its sleep level; one `asleepIn(v)` shared with `ambience.js`), `body-fx.js` (`createSleep`: the dark eased in and out), node tests in `tools/sky.test.mjs` and `tools/body.test.mjs`.
- Affects: the map's night and dusk fill, today stepped to each chunk's end the moment the chunk lands (`apply` before `playClock`); the world's muffle, today only the body's; the ambience's asleep test (moved, same rule); the `sleep` shot, taken ~600 ms after waking, now during the ease out of the dark.
- Stays green: `node --test tools/*.test.mjs` (body, sound, ambience, page, steady); `shots.mjs --run` and `--shot sleep`; the steadiness checks (they record no map alpha).
- First red: `sky.test.mjs` "the light eases across a night's chunks" fails on the missing `sky.js`.

Revised (review): keying the light on each view could still step when two views land between frames, or when the first act's view lands before a chunk plays → `createSky` keys each new minute from what it last drew (minute played, light), not from the last view; equal minutes divide by nothing.
Revised (review): a dawn tint on while the phase is Dawn would step off when the phase turns Day → the dawn tint rises and falls with the dim (4·dim·(1−dim)), nothing at night's end or full day.
Revised (review): the ambience's bus glides back from its asleep level with a 2 s time constant, ~5 s to 90 % → waking glides it back at 0.4 s, falling asleep keeps 2 s.
Revised (review): the `sleep` shot is taken 250 ms after waking, mid-ease → the shot waits 1.5 s after idle so it reads the woken body.
Revised (review): a frame with the canvas hidden would leave the sleep dark stale → the sleep level steps before the hidden-canvas return; reduced motion snaps it.
Revised: the host's dropped-asleep job is `ViewBuilder.KindOf(sleep)` (GameHost.cs:216), kind `sleep` → one `asleepIn(v)` covers a chosen and an unchosen sleep.
Revised: main.js handed the map `displayMinuteOfDay`, which nothing read → removed; the map reads the absolute `S.displayMinute`, so a day's wrap needs no care.
Revised: the `sleep` shot's waking alone can't show the dark → a new `asleep` shot fails unless, 2 s into a sleep, the player is still asleep and the map's middle averages under 20 of 255.
Revised: `shots.mjs --run` fails at its save step with `TypeInitialization_Type, Survival.Save`, on main too since #864; open PR #883 fixes it → `--run` checked on a scratch merge of this branch with #883's head, not on this branch alone.
Revised (review): the clock turns to night at a dim of 0.9 (Weather.IsDark), not 1, so the dusk and dawn tints still stepped ~0.04 at the turn and the test's clock hid it → the tints rise and fall over a dim of 0 to 0.9, and the test's clock turns at 0.9.
Revised (review): the dusk tint, a flat 0.1 through dusk and last light before, now rises and falls with the dim (peak 0.12) like the dawn's → kept: a flat tint steps on at dusk and off at night.
Revised (review): the bus glide chose its rate from the gain it made → `mixOf` gives `busFadeS` from asleep; `SLEEP_MUFFLE` → `SLEEP_MUFFLE_LEVEL`; the map's `asleep` (a level) → `sleepDark`; the tints mixed key by key → one mix over the light's keys; ui-rules.md's body list names the sleep's dark.
Follow-up: before noon any dim counts as Dawn (Weather.LightPhaseAt), so an overcast morning shows the dawn tint and turns it to the dusk tint at noon; needs the phase to follow the sun, not the clock's half of the day (#103's territory).
