Last modified: 2026-12-23

# Calm animals and things step five minutes at once

The world's clock still goes a minute at a time, but not everything on it has a minute's work each time. Two things now step
every five minutes, on the world's clock, so every way of stepping the world still agrees:

- **A calm animal** (`Fauna.Stride`): whole, unafraid, winded by nothing, wanting for nothing that harms it, and sleeping, resting,
  standing or grazing. It lives up to five minutes of its body and its bite at once and then counts them down. It still looks about
  on every glance and is still stirred by a threat, and hurt, afraid, walking, hunting or feeding on a kill it goes minute by minute.
  A stride cut short is not lived again
  (`BodyState.StrideLivedThroughMinute`), except for wounds, which a stride never lives: an animal hurt mid-stride bleeds at once.
- **Every stack and carcass** (`ItemEffects.StepMinutes`): wetting, drying, freezing and rotting.

An animal also settles to what it does for longer: a bite is chosen for five minutes and not one, grazing for up to an hour and
not half, and one lying up with no sleep owed is asked again after an hour and not a quarter.

People, fires, fights and stations go minute by minute as before.

This re-opens two records. "Item effects tick every minute" named a cadence on the clock as the first thing to reach for when the
minute became too slow. "The settling pass is world generation" turned coarser stepping down on 2026-12-12, and nothing on it
records a measurement; this one has them:

- **Time**, against main of the same day, both at once on two cores each: the food bench, the same days on both, 506 s to 268 s; the
  NPC bench over three sets of seeds, 572 s to 335 s, 476 s to 277 s and 461 s to 233 s. Some of that is work saved with no change
  in stepping, made in the same PR: a plan no longer searched twice in one decision, a herd sharing one look, and the sky's sums kept.
  On main as it stood when this merged, a shorter food bench: 129 s to 76 s.
  The settling pass gains less, 56 s to 45 s and 106 s to 84 s, since its band of 20 people still plans and lives by the minute.
- **The food chain** (12 seeds, 28 days): each kind's numbers within 3%, its burn within 1%, wolves', hyenas' and sabre-tooths' kills
  within the spread between seeds.
- **People** (44 seeds, 20 to 30 days, about 795 person-days each): 15 deaths on each, 7 fights and 8, 81 and 71 nights without a flame. Flees were 27
  and 60: most of the gap is four of the first 12 seeds, and the last 16, run to check it, gave 8 and 10.

**Considered options:**
- **A stride of 15 minutes, to the next glance** (not taken): the same idea, but a hungry animal would eat a quarter hour's grazing
  before looking up, and most of the saving is had by five.
- **An hourly or daily step for the whole world** (not taken here): a hunt, a fire and a cold night are all shorter than the step, so it needs a
  model of its own for each, not a longer minute. It is the way to simulate years, and is left for that question.
- **Lazy catch-up** (not taken): "No lazy catch-up unless it is necessary" stands. A stride is lived ahead, on the clock, not
  worked out when someone reads it.
