# No ticket: NPCs that froze by their own hand

Hypothesis:
- Changes: `FirePlan` in `Sim/Minds/Deciding/Warmth.cs`, whose plan is called impossible when carried tinder will not light
- Affects: every person's warmth plan, so every NPC winter
- Stays green: `NpcTests`, the fire tests
- First red: a test that a person with wet tinder goes for dry

Revised: the plan gives up on wet tinder → following the dead hour by hour showed three other faults: dry tinder fed to a lit fire, half-hour rests by a fire with minutes left, and ankle-deep water under dry snow soaking a body whole
Revised (test `NarrationTests.WhatIsToldLive_IsNotToldAgainInTheReceipt_AndTheTimeAwayIsToldOnlyThere`): its companion's second pick-up was tinder to feed the lit fire → a log lies in the pile for it to pick up
Revised: the NPC's forecast alone keeps tinder off a lit fire → tinder is no fuel for anyone: struck, or a strike's worth onto embers
Revised: a rest is planned no longer than the fire is thought to last → flames dying to embers end what anyone awake beside them is doing
Revised (test `FireForecastTests.EveryFuel_IsReachable` and its shared `Stepped`): tinder counted as a fuel to reach → it is skipped, and `Stepped` puts on the forecast's own `Next` first, as that may be tinder on embers
Revised (test `ForecastTests.AddFuel_RefusesASliver_WithTheRoomItNeeds`): tinder was the sliver, and a burning fire no longer takes it → peat
Revised (review): tinder was offered for embers by its full peak heat, and a strike's worth burns at half of it, so an NPC could spend strike after strike under birch that never caught → the tinder is tried on a copy of the fire, and offered only where wood burns on after it
Revised (test `Tinder_StartsAFireOrItsEmbers_AndFeedsNone`): its log was birch, which plain tinder cannot light → pine, on cooler embers
Follow-up: in a freezing winter with snow down, nearly all found tinder is too wet to light, and nothing makes dry tinder from dry wood; whether a knife should shave it is a design call
Follow-up: tinder of one kind is one stack, so wet tinder picked up wets the dry tinder already carried
Follow-up: hands gone numb drop the plan for a fire, and nothing plans it again when they recover; a faculty crossing its threshold could interrupt as a dying fire does
