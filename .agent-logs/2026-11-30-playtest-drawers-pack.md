# Playtest 2026-11-30 (second notes): drawers, pack, item cards, vitality

Ask (Jack, playtest voice notes and log 2026-11-30; decided in the session): the second of three PRs (the first is
#478, bugs and layout). Vitality back as the player's main health stat ("it's the player's main health stat"); the
dock slimmed (Sleep and Wash under Body, Wash only when it would help; Pile, Overhang and the fire one Camp drawer;
one improve action with a material picker); one pack list with each item's amount, weight, kind colour, and its
actions on a click; a count on put down and take; an item card of derived stats laid out as label and value rows ("not
dot-separated: very hard to parse at a glance"; "stats and a utility like cutting, not hand written and not a list of
recipes"); Make shows what you can make first and lets you pick between alternative ingredients; the fire drawer's
stats first, odds one line a factor, snow melt's time; a tile's remembered forage on inspect.

Scout (existing behaviour):
- Body.Vitality is the mean of the faculties' shares against a fresh body (#236); combat (threat, courage, boldness,
  the blow), Fauna.Weakest, CombatObserver, the fight screen's condition word, Cli and BalanceReport read it.
  Body.TissueVitality is the lowest of breath, blood and consciousness (effects aside); Alive and Priorities' health
  read it. The strip has four vitals (GameHostTests pins 4); ui-design.md says four bars.
- VerbDto carries no item: the page cannot tell which resource or gear a verb acts on. PutDown/PickUp move the whole
  stack. ActDto has Minutes only, checked against a verb's Durations.
- PackDto: StackDto(Resource, Name, Kg, Amount), GearDto(Kind, Name, ConditionPct, Slot): no weight, no kind.
- Improve verbs: one per ShelterStat x carried shelter material, "Improve {stat} with {r}".
- Recipe alternatives ("A|B") are taken in listed order by Making.TakeMaterials; Make has no choice.
- FireDto(Phase, Burning, FuelHours, TemperatureF, CharcoalKg); the Sim has fuel by kind, burn rate, heat, embers;
  a station's melt has a forecast (Stations.Forecast) the view does not send.
- TileMemory.ForageDensity is remembered on a visit; the map view does not send it.
- No saved type needs to change.

Hypothesis (design):
- Vitality: Body.Vitality becomes the lowest of breath, blood and consciousness (TissueVitality's read, which goes);
  the faculty mean is renamed Fitness, so combat and hunting read the same numbers. GLOSSARY: Vitality is how near
  death a body is; Fitness the old overall read. The strip gets a fifth bar, health, from Vitality, with the
  Priorities health level as its priority; the Body drawer leads with it and names the lowest of the three.
- One field ties a verb to what it uses: VerbDto.Item (a resource or gear code). Improve verbs also carry Group
  ("Improve insulation"), so the page shows one action a group with the items as a picker. Pack rows find their verbs by
  Item.
- Amounts: a verb that moves a stack offers Amounts (label and kg, like Durations), and ActDto.Kg picks one; the host
  checks it is offered and rebuilds the PutDown or PickUp with it.
- Pack: StackDto and GearDto gain Kind (the resource's category, tinder from Fire.Tinders; gear's category) and
  Card (rows of label and value, derived in the host from GearDef, ResourceDef, Fire.Props, Shelters.Materials,
  remedies). GearDto gains KgCarried. Worn gear is in the list too.
- Make alternatives: Make gains Prefer (the resources chosen for inputs with alternatives); Verbs emits one Make verb a
  combination the pack can supply (inputs with one choice held collapse to one verb); TakeMaterials takes the preferred
  first. The page shows the choices as chips on the recipe.
- Fire: FireDto gains fuel by kind (name, kg, burning), heat, embers left; station work in progress (melt) its finish.
- Tile forage: PlaceMarkDto gains Forage (the remembered word) for tiles foraged; foraged tiles count as notable.
- The page: dock = fire/camp, forage, make, wait, rest; Camp drawer (fire, shelter, pile); Body drawer gains Sleep and
  Wash (Wash shown while dirty or bloody); Pack drawer as one list.

Revised (design review): the host would decide which of breath, blood and consciousness limits vitality from
BodyReadOut, whose consciousness counts effects, while Alive does not → a Sim read, Body.VitalityLimit, beside Alive.
Revised (design review): "health" is a word the glossary avoids → the bar is Vitality. The fight screen's condition
word read Fitness only, so a dying player could read "unhurt" → it reads the lower of the two.
Revised (design review): VerbDto.Item and Group would be the host inventing what the Sim knows → the Sim's Verb names
its Item; choices (amounts, improve materials, ingredients) are one mechanism, Verb.Variants (label, activity,
refusal), built by Verbs as Durations are and picked by index (ActDto.Choice), so the host builds no activity.
Revised (design review): item cards built in the host from four systems' tables → a Sim read, Items.Facts, label and
value rows, each from the system that owns the number; the host only carries them.
Revised (design review): Make is saved inside Doing → Make.Prefer (one resource) is additive; one preferred resource, not a
list, so record equality holds. The fixture holds no Make in Doing, so its bytes did not change.
Revised (design review): Wash shown only while dirty would be a rule in the page → Verbs offers Wash only while Dirty
or Bloody, as NPCs decide (Npc.cs).
Revised (design review): embers left had no read → a Fire read.
Revised: 70% blood left reads consciousness, not blood, as vitality's limit: lost blood dims the mind first
(BloodAndBreath.Conscious) → the limit test loses a lung instead.
Revised: the improve verbs still showed three rows of six materials each, Jack's "million buttons" → the camp
drawer shows one material picker the three improve buttons share (the choice index is the same for each).
Revised: the web build served its precompressed main.js.br over a copied main.js, so a hand-copied page looked stale →
checked against a fresh publish.
Revised: a count stepper became chips of fixed parts (1, 2, 5, 10 pieces and all; a quarter, a half and all), the
same mechanism as the other variants, so the page sends an index and never an amount.
Revised (review): the item card's warmth divided by ten where the clo is ten times the insulation → Items.CloValue.
Revised (review): the Wash offer re-read dirt and blood in Verbs → Work.WashWouldHelp, owned by the wash.
Revised (review): an ingredient chip could name one held in too little, and the make took the other → only an
alternative that covers the input alone is offered.
Revised (review): the vitality bar took Priorities.Health, which counts bleeding and fever, so a full bar read red →
Priorities.VitalityPriority, from vitality alone; bleeding keeps its own alert.
Revised (review): Make's detail did not say what the result is → it shows the result's Items.Facts.
Revised (review): a pile's Take did not say how many → "Take 2 pieces of pine firewood".
Follow-up: Make.Prefer is not in the save fixture's SampleWorld (save-format.md, step 5).
Follow-up: a recipe with two inputs that may each be any of several offers a choice on the first only.
