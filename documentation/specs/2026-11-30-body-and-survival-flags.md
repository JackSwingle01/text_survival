Last modified: 2026-11-30

# Body and survival: the flagged items

Spec for issue #58, part of the map #49. Written 2026-11-30 from the grilling with Jack. This is a dated
record of what was planned. The lasting term is in `GLOSSARY.md` (felt air, added in this grilling). No
decision record: no choice here is both hard to reverse and surprising.

It settles the parity audit's body and survival items that #58 holds: BOD-8, 12, 13, 16, 19, 20 and 21.
BOD-18 (the healing gate) moved to #206. Three items are kept as they are, two are dropped, and two change.
Two changes came out of the grilling and are not audit items: wind is counted once, and two new effects
(Sore and Stiff) are added.

## Problem Statement

- **"Feels like" can't say why.** The felt air's breakdown lumps wind, sun and rain or snow into one
  "Wind and sky" term, and hides the place's own cold (a pass stage, the Wind Gap) inside "Air". A player
  freezing at the pass can't see that the pass is the reason. The breakdown is also a hover tooltip, which
  a phone can't open.
- **Wind is counted twice.** The same wind lowers the air the body feels (wind chill) *and* raises the
  body's convective loss *and* pushes through its clothing. A wind chill index already *is* convective loss
  expressed as a temperature, so the first and second count one thing twice. Measured on the starting
  player (70.6 kg, 1.15 clo, standing still): at 32°F in a 22 mph wind, wind chill alone takes the core to
  95°F in 4.6 h, convection alone in 3.2 h, and both (today) in 2.3 h, against 7.5 h in still air. The total
  happens to land near ISO 9920's wind correction for clothed people, because each channel alone is too
  weak. The result is about right, but the structure is wrong, and the felt air's wind term reports wind
  chill, which is no longer what the body loses.
- **Waiting is the wrong size and comes twice.** Wait and Rest each run 60 minutes. The old game's wait
  was 5. A wait is for a fire to build or meat to cook, and an hour overshoots both. Rest is not better
  than Wait: the two burn the same, stand at the same distance from the fire, and neither repays sleep
  debt. Rest only lies on the ground, which on wet ground without bedding soaks you to 70% where standing
  wets only your boots. Two verbs, one of them never the better choice.
- **Hard work and hard nights cost nothing but food.** A day of chopping and a night on bare rock leave
  the body as they found it, apart from energy burned and sleep debt. The old game marked them with Sore
  and Stiff, but through events, which are gone.
- **Seven audit items are still open.** Each needs a decision written where the audit keeps them.

## Solution

- **Felt air, share by share, behind a popup.** The breakdown has these shares: Air, Place, Wind, Sun,
  Rain or Snow, Shelter, Fire, Torch and Bedding. Each is shown only when it moves the felt air, and they
  add up to it exactly. The always-on display shows only the number. Tapping or clicking it opens a popup
  with the shares, on a phone too.
- **Wind counted once.** Wind chill comes out of the body's heat balance. The wind acts only through
  convection and through the clothing. That curve is re-fitted so total heat loss stays near today's and
  near ISO 9920's correction. The felt air's Wind share becomes the still-air temperature that would take
  the same heat from this body, so the number tells the truth about the wind.
- **One Wait, ten minutes.** The player has one waiting verb, Wait: standing, 10 minutes, stopped by what
  stops it today. Rest is no longer offered to the player. Sleep is what lies down.
- **Sore** builds with the activity level, a little per hour of hard work, fades slowly awake and fast
  asleep, and costs a little moving and manipulation. Normal days never notice it. Days of heavy work
  without sleep do.
- **Stiff** builds while asleep on the ground, less on good bedding, and fades within two hours of waking.
  It costs moving.
- **The audit records each decision.**

## User Stories

### Felt air

1. As a player, I want the felt air's breakdown to show the place's own cold as its own share, so that I
   can see the pass, not the weather, is what is freezing me.
2. As a player, I want wind, sun, and rain or snow as separate shares, so that I know whether to get out
   of the wind, get under a roof, or wait for the sun.
3. As a player, I want the shares to add up exactly to the felt air, so that the breakdown is the same
   arithmetic that is cooling me.
4. As a player, I want shares that change nothing left out, so that a calm, dry night shows only what
   matters.
5. As a player, I want only the felt-air number always on screen, with the breakdown one tap away, so that
   the screen stays quiet.
6. As a player on a phone, I want the breakdown to open with a tap, so that it is not lost to a hover I
   can't make.
7. As a player, I want the shelter, fire, torch and bedding shares as they are today, so that nothing I
   could already read is lost.
8. As a player, I want the Wind share to say how much colder the wind makes me, given my clothes, so that
   better clothing visibly shrinks it.

### Wind counted once

9. As a player, I want wind to cool me once, through my skin and clothing, so that the danger of wind is
   the physics and not an artefact.
10. As a player, I want a windy day to stay about as dangerous as it is today, so that the change does not
    upset the game's balance.
11. As a player, I want a shelter's wind cover to keep cutting the wind at my body, so that a windbreak
    warms me as it does now (BOD-19).
12. As a player, I want a fire and a shelter to warm me from the real air rather than a wind-chilled one,
    so that their warmth reads one consistent air.
13. As an NPC, I want my forecasts of a walk's cold to read the same wind rule as my body, so that what I
    plan for is what I live.
14. As a developer, I want one rule for wind on a body, so that changing it changes every reader.

### Wait

15. As a player, I want Wait to run 10 minutes, so that I can wait for a fire to build or meat to cook
    without overshooting by an hour.
16. As a player, I want Wait to stop for what stops it today (a predator in sight), so that a short wait
    is as safe as a long one was.
17. As a player, I want one waiting verb, so that I never have to work out which of two identical verbs
    is better.
18. As a player, I want to wait standing, so that wet ground soaks only my boots.
19. As a player, I want Sleep for lying down, so that the one verb that lies down is the one that rests
    me.
20. As an animal or NPC, I want to keep lying up as I do today, so that the change to the player's verbs
    does not change how the valley lives.

### Sore

21. As a player, I want hard work to make me a little sore, so that heavy labour has a cost besides food.
22. As a player, I want soreness to build faster the harder I work (walking less than chopping), so that
    it follows the activity level the game already uses for my energy.
23. As a player, I want idle work, crafting and waiting to make me no sorer, so that a quiet day costs
    nothing.
24. As a player, I want soreness to fade slowly awake and fast asleep, so that a night's sleep is what
    clears it.
25. As a player, I want a normal day's walking to leave a soreness I barely notice, so that it only
    matters when I push.
26. As a player, I want days of heavy work without sleep to leave me noticeably slower and clumsier, so
    that pushing has a price.
27. As a player, I want soreness to show among my conditions with its severity, so that I can see it
    building.
28. As an NPC, I want to get sore by the same rule, so that people are built the same way.
29. As a developer, I want animals left out, as they are for deprivations, so that the herds' balance does
    not move.

### Stiff

30. As a player, I want sleeping on bare ground to leave me stiff, so that bedding is worth making.
31. As a player, I want good bedding to mostly prevent stiffness, so that the better the bed, the better
    the morning.
32. As a player, I want collapsing asleep where I stood to count as sleeping on the ground, so that
    exhaustion has the same morning cost.
33. As a player, I want stiffness to wear off within two hours of waking, so that it is a slow start and
    not a lasting wound.
34. As a player, I want stiffness to slow my moving, so that a hard night shows in the first hour's walk.
35. As a player, I want stiffness to show among my conditions, so that I know why I am slow this morning.

### Kept and dropped

36. As a player, I want a destroyed organ (an eye, an ear, a kidney, the liver) to stay destroyed, so that
    a grave wound is permanent (BOD-16).
37. As a player, I want my body to be the sourced human (68 kg, 38% muscle, 15 to 18% starting fat varying
    by run), so that the numbers come from people (BOD-20).
38. As a player, I want honey to be plain calories, so that no folk sugar rush is modelled (BOD-13).
39. As a developer, I want Fear, Shaken and Paranoid dropped, so that no effect exists that nothing in the
    simulation can cause (BOD-12).
40. As a developer, I want each of the seven audit items to record its decision in the audit, so that the
    map shows them settled.

## Implementation Decisions

### Felt air (ticket 2, blocked by 1)

- `Sim.Feels` returns the shares in this order: Air, Place, Wind, Sun, Rain or Snow, Shelter, Fire, Torch,
  Bedding. Air is the sky's air alone. Place is the tile's own temperature difference. Sun and Rain or
  Snow are the exposure's existing additions. Each is an exact difference, so the shares still sum to the
  felt air. The Rain or Snow share is named by what is falling.
- **The Wind share comes from the body model** (ticket 1): the still-air temperature at which this body,
  in these clothes, would lose the same sensible heat, minus the air before wind. So `Sim.Feels` reads the
  person's body and clothing as well as the exposure. A share that changes nothing is left out, as today.
- The view sends the shares in the same shape as today, a list of named terms. The web page shows the
  felt-air number alone. A tap or click on it opens a popup listing the shares, signed and coloured as the
  tooltip does today, with the same open, dismiss and phone behaviour as the page's other detail popups.
  The hover tooltip goes.

### Wind counted once (ticket 1)

- **The body's air has no wind chill.** The air a body feels is the sky's air, the place's cold, the sun's
  and precipitation's additions and the shelter step, with no wind-chill term. Wind reaches the body only
  through convection and through the clothing (`Body.TotalThermalResistance`), reading the one wind at the
  body (`Exposure.WindAt`, unchanged).
- **Re-fit the wind curve.** The convective and clothing wind terms are re-fitted so that, for the
  starting player standing still, total sensible loss against still air stays within ±15% of today's
  ratios: ×1.37 at 9 mph, ×1.82 at 22 mph and ×2.56 at 45 mph. At 8 mph and below, check it against ISO
  9920's wind correction for clothed people, which gives about 64% of still-air insulation at 3.5 m/s.
  Above that, ISO 9920's fit doesn't apply, so today's ratios are the target.
- **Fire and shelter read the real air.** The shelter step and the fire's warming (`Fire.WarmthAgainst`)
  start from the air before fire without wind chill. Their constants are not changed. A sheltered fire's
  warmth moves only by as much as the starting air moves.
- **Every reader follows.** NPC walk forecasts and the multi-leg forecast read the same rule, since they
  build the same survival context from the same exposure. Things (meat, snow, racks, caches) never read
  wind chill and are unchanged.
- **Wind chill stays as a helper** only if something other than a body still reads it. Otherwise it goes.

### Wait (ticket 3)

- The player's tile verbs offer Wait (`Wait` activity, standing, 10 minutes) and Sleep. Rest is no longer
  offered. The Rest activity stays for animals and NPCs, unchanged.
- Wait's interruptions are those of today. It does not stop when a transformation finishes. That was
  decided against.
- The CLI keeps its `wait N` and `rest N` commands, which take any minutes. The CLI is a developer's tool
  and the Rest activity still exists.

### Sore and Stiff (ticket 4)

- Two new effect kinds, Sore and Stiff, each with a row in the body's effects table. Like Wet, their
  severity is set by the survival minute, so their row fades nothing on its own (`severityPerHour` 0). The
  rows hold what they take off the body functions: Sore takes Moving −0.3 and Manipulation −0.1 at full
  severity; Stiff takes Moving −0.3.
- **Sore**, for people only (the same rule that limits deprivations to human bodies). Each minute it
  builds by 2% × (activity level − 1) per hour, never negative, and fades 0.5% per hour awake or 6% per
  hour asleep. Severity stays in 0 to 1. With today's levels: walking, foraging and butchering +1%/h,
  chopping +1.6%/h, idle and crafting +0. A fight's activity level is 1.0, since its strikes pay their own
  energy, so a fight alone makes no one sore.
- **Stiff**, for people only. Each minute asleep with the body resting on the ground (sleep, or collapsing
  asleep), it builds by 7.5% × (1 − the bedding's ground protection) per hour. Awake, it fades 60% per
  hour. Severity stays in 0 to 1.
- The survival context gains how the body touches the ground (the surface contact the hold already
  knows). Today it carries only the bedding's ground protection, which is 0 both standing and on bare
  ground.
- Both numbers are starting values, tuned in the balance pass.
- Both show in the player's conditions as other effects do, with their severity.
- **The save changes**: two new effect kinds. Follow `documentation/save-format.md`: regenerate the
  fixture and extend the sample world so it holds a Sore and a Stiff body.

### The audit

- The spec's PR writes each decision into `documentation/rebuild/2026-11-22-parity-audit-items.json`'s `decision` field for
  BOD-8, 12, 13, 16, 19, 20 and 21, dated 2026-11-30.

### Ticket order

1. Wind counted once.
2. Felt air shares in a popup, blocked by 1 (its Wind share is ticket 1's).
3. Wait.
4. Sore and Stiff.

Tickets 3 and 4 are independent of each other and of 1 and 2.

## Testing Decisions

A good test drives the seam the player's minute already goes through and checks what a player or the
balance would see. It never checks how a helper computes it. The expected numbers come from this spec
and its measurements, not from the code under test. Every seam below exists already; none is new.

| Risk (what goes wrong, for whom) | Check | Seam | Prior art |
|---|---|---|---|
| Wind still counted twice, or the re-fit makes windy days much safer or deadlier | Unit: loss ratio against still air at 9, 22 and 45 mph within ±15% of ×1.37, ×1.82 and ×2.56 for the starting player; no wind-chill term in the body's air | `Body.CalculateHeatBalance` with a survival context | `SurvivalTests` |
| A shelter stops cutting the body's wind (BOD-19 kept) | Unit: the same exposure with and without shelter wind cover, the sheltered body loses less | `Exposure.At` into the survival context | `ExposureTests` |
| Balance drifts (deprivation timelines, death by cold) | Agent-driven run: `BALANCE_REPORT` before (main) and after, wind cases compared | the balance report | CLAUDE.md, Verify steps |
| Felt air's shares stop adding up, or one goes missing | Property: for random weather, tiles and activities, the shares sum to the felt air, and a share that changes nothing is absent | `Sim.Feels` | `FeelsTests` |
| The Wind share lies about the body | Unit: warmer clothing makes the Wind share smaller in the same wind; calm makes it absent | `Sim.Feels` | `FeelsTests` |
| The place's cold is still hidden | Unit: on a tile with its own temperature difference, the Place share equals it | `Sim.Feels` | `FeelsTests` |
| The popup can't be opened on a phone, or the number disappears | Node page test plus a `--phone` screenshot with the popup open | `main.js` | `page.test.mjs`, `shots.mjs` |
| Wait still runs an hour, or Rest is still offered | Unit: the player's tile verbs offer Wait for 10 minutes and no Rest | `Verbs.At` | `VerbsTests` |
| Animals or NPCs lose their lying up | Existing fauna and NPC tests stay green; no change to the Rest activity | — | the fast suite |
| Sore builds when idle, or never clears | Unit: an hour at each activity level builds the spec's amount; a sleep of 8 hours clears about 48 points; idle builds none; severity stays in 0 to 1 | `Body.Process` | `SurvivalTests`, `EffectsPropertyTests` |
| Sore reaches animals | Unit: an animal's minute leaves no Sore | `Body.LiveNeeds` / the herd's minute | `SurvivalTests` |
| Stiff builds standing or on good bedding as on bare ground | Unit: 8 hours asleep on bare ground gives about 60%, on bedding less in proportion to its ground protection, awake standing none; an hour awake fades 60 points | `Body.Process` | `SurvivalTests` |
| Sore and Stiff take the wrong body functions | Unit: at full severity, moving and manipulation fall by the row's amounts | the body's tiers | `CrippledVerbsTests` |
| Saves silently change | Save fixture regenerated and its diff read | `SaveFixtureTests` | `documentation/save-format.md` |
| What the player sees | Agent-driven run: CLI `--seed N` sleeping on bare ground then `status`; the web page with the popup open | CLI, web | CLAUDE.md, Verify steps |

Run the touched test classes each cycle, and the fast suite before each PR.

## Out of Scope

- **Waiting until cooking finishes or a fire builds.** It was decided against. A fire building up has no
  event in any case.
- **A load costing energy.** A heavy pack slows walking but burns no more. Sore would pick it up for free
  once it does. Filed as its own ticket.
- **A stimulant (ephedra).** A chewed steppe plant that hides tiredness without repaying sleep debt.
  Filed as its own grilling ticket, `needs-user`.
- **Fear for NPCs' decisions.** That belongs to the NPC work.
- **Sun and precipitation as heat-balance terms.** They stay as additions to the felt air, as today.
- **Regrowing organs** (the liver) and **rose hip tea**.
- **Final balance numbers.** Sore, Stiff and the wind fit are starting values for the balance pass.

## Further Notes

- **Kept as they are:**
  - BOD-16: destroyed organs stay destroyed, every organ, no exceptions.
  - BOD-19: a shelter's wind cover cuts the wind at the body, not only the air's wind chill.
  - BOD-20: the player's body is the sourced Human.
- **Dropped:**
  - BOD-12: Fear, Shaken and Paranoid were applied only by events, so nothing in the simulation could
    cause them. Sore and Stiff come back on new causes (above).
  - BOD-13: honey's Energized is dropped (a sugar rush is folk physiology). #56's spec already covers
    the teas.
- **The measurement behind the wind fix** was a throwaway probe. It ran the real survival minute for the
  starting player in fixed contexts, with wind chill and wind-driven convection switched on and off
  separately. It recorded hours until the core reached 95°F, and sensible loss at a warm core:

  ```
  standing still          | still air | chill only | convection only | both (today)
  32°F, 22 mph            |   7.5h    |   4.6h     |   3.2h          |   2.3h
  10°F, 22 mph            |   3.6h    |   2.4h     |   1.9h          |   1.4h
  -10°F, 45 mph           |   2.4h    |   1.6h     |   1.0h          |   0.7h
  loss vs still air today:  9 mph ×1.37 · 22 mph ×1.82 · 45 mph ×2.56
  ```
