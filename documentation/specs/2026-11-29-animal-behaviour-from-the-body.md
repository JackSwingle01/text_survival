Last modified: 2026-11-30

# Animal behaviour from the body

**Draft, not yet grilled.** Written 2026-11-29 from the conversation with Jack that diagnosed why wolves
rarely eat caribou. It records what was decided, the directions Jack wants with their conditions, and what
is still open. The decided parts are decision records; everything under "Directions" and "Open" is not
settled and must not be built as written without a grilling.

## How we got here

Wolves rarely eat caribou because the two seldom meet. Caribou herds barely move: a median caribou moves 0
tiles a day and about 1 km in 90 days, because idle grazing never compares tiles and grazed ground regrows
in four weeks. Wolves sense 13 tiles and search by random 11-tile hops. Once a pack does reach caribou it
kills almost every time, because the hunt reads a measured table that ignores the animals' real state.
Trying to fix it with search knobs (a longer hop, looser pack readiness, rest breaking for prey) moved the
problem elsewhere: hyenas wiped out caribou, packs split, bison killed more wolves. The cause is a set of
flags and tables, each added for one failing case, standing in for models of the animals themselves.

A replay of two valleys, the probes behind these numbers and a dependency board were made in that session
(the board: "Animal Behaviour Dependencies"). The diagram is kept in `documentation/clean-room-architecture.md`,
"Animal behaviour".

## Decided

- Decision "Content holds what things are built from, not forecasts".
- Decision "Behaviour comes from what an animal is built from": roles and flags go; one contest forecast in
  Combat drives hunting, fear, flight, pressing and yielding, before and during a fight.
- Decision "One noticing model for every agent": sight, smell and later hearing, with scent and stealth read
  the same way for people and animals.
- Decision "Animals move for reasons the world gives them": no migration force.
- Decision "The valley may swing, but must recover".
- Combat owns the contest forecast and they change together, as every forecast is owned by its system
  ("Where things go", Forecast).

## Directions (wanted, not designed)

- **Faculties read from a body plan.** Speed, strength, the force of a bite or blow, reach and the senses come
  from the body (legs and gait, muscle, natural weapons such as teeth, claws, antlers and hooves, eyes, ears,
  nose) and its state, so the species-level speed, attack and sense multipliers go and new body stats are added
  where needed. A held weapon plugs into the same read as teeth. Smell becomes a capacity of the nose. A
  person's faculties must stay what they are today unless a change to them is decided.
- **The forecast is a real calculation, cached.** Preferred over a fitted formula: worked out from the bodies,
  stored on the animal, and recomputed when it goes stale or an event evicts it. Some staleness and noise is
  fine, because agents aren't meant to have perfect knowledge.
- **Forage depletes and regrows slowly, per item.** Some items take on the order of ten years to grow back
  fully (a tentative figure), and an area can be stripped completely, forcing animals and people to travel.
  Herds go where their food is, so following animals can lead to food, and old grazing grounds look bare.
  Save size and performance matter (for example, merging tiles in the same state, keeping only ground that has
  been worked) but are secondary for this game.
- **Births follow food.** A surplus of food leads to births; a lack of it, to none. Lower priority while edge
  arrivals keep the valley regulated.
- **Diet as the gut.** What an animal can eat, and how much it gets from it, may come from its digestion,
  replacing the diet list and the grazing rate. Later. (The omnivore's five-times faster grazing, an old-game
  leftover, is already gone: an omnivore grazes a tile down by what it eats, as a herbivore does.)
- **Hearing.** Planned as the third channel of noticing.

## Open questions

- Does fear ease when a predator is fed?
- Which body-plan stats, and in what units?
- Does the cave bear eat meat? (Its current temperament, which switches hunger off, was not a decision.)
- A den: a habit of the body or social structure, or the rest spot an animal returns to?
- How noticing combines sight, scent and sound into one chance.
- How the sabre-tooth's stand-in "grazing" for small game ends: small prey as real animals, or something else.

## Proposed order (not agreed)

1. The standards changes that keep agents from adding flags: "Model causes, not outcomes" and
   "Self-documenting" (principles-code.md), and the species row of "Where things go".
2. Faculties from the body plan, with the person's numbers held.
3. One noticing model.
4. The contest forecast in Combat, cached on the animal.
5. Combat's own choices read the forecast.
6. Roles, flags and the hunt tables removed.
7. Forage depletion and slow regrowth; then births from food.

## Architecture tests (proposed)

Modelled on the body refactor's `BodyTierTests` and `CapacityReadTests`:

- Species data holds construction stats only: a ratchet on the species row's enum and bool fields and on
  outcome tables in content.
- Decisions don't read species classifications: outside reads of `Role`, `HerdBehavior`, `IsSmall` and similar,
  listed by member, shrinking to none.
- One noticing model: only it reads line of sight, scent reach and sound reach.
- Combat owns the contest forecast: no other system works out fight outcomes; `ForecastTests` checks it
  against real fights across varied bodies (lame, starving, big, small).
- A person's faculties stay at today's values through the body-plan change.
