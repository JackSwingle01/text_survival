# #1157: Darkness cuts sight down to a floor, and a fire lights the ground around it

Hypothesis:
- Changes: `Weather` (light at a tile, with a `LightNow` read for many tiles in one look), `Fire` (how far each flame lights, from its heat), `Sight` (a reach with a floor, cut by the light on the tile looked at), `Noticing` (the same reach, times a species' dark sight), `species.json` (`darkSightPct`), `Work.MinutesUntilTooDark` (a neighbouring flame's light in the forecast), the page's DTOs and firelight pool
- Affects: a clear midnight shows as many tiles as noon today; a flame lights its own tile only; every `LightLevel` reader (work refusals and pace, odds, foraging, crossings) sees a neighbouring flame; the map, memory, sightings, tile sheets and NPC and animal plans read sight or noticing; the forecast of the dark reads flames on the tile only; `SightView` is recast on tile, budget, sees and ice season only; a cave floor is dark by day too, so it is seen only by a flame or from beside it
- Stays green: day sight and noticing (`SightTests`, `NoticingTests`), `LightTests`, save fixtures (no saved type changes), the architecture tests that keep light in `Weather` and rays in `Noticing`
- First red: a new `SightTests` night case fails on a clear midnight seeing as many tiles as noon
- Seams under test: `Weather.LightLevel`, `Sight.InView`/`Sight.Visible`, `Noticing.Notices`/`Sees`, `Work.MinutesUntilTooDark`, the view DTO (`GameHost.View`)

Revised: no user to confirm the seams → took the public reads the ticket names and the page's DTO, since they are what players, minds and the page call
Revised (review): Bear Cave and Ice Crevasse are dark inside but stand in the open, so reading their inside light would hide them at noon from 2 tiles off → looked at from another tile, a dark site shows its outside, under the sky; only a cave's floor stays dark to a looker
Revised (review): the view's key would miss a noon fire at a cave's mouth, which lights the floor inside → every flame near enough goes in the key, and a flame's reach is kept to the half tile so a steady fire keeps its view
Revised (review): a torch's light read off `torchIntensityPct` would move when combat is tuned → light gets its own constants in `Fire`
Revised (review): the scans' radius was the day's budget, under the floor in a whiteout → the scan takes the larger
Revised (review): the player's look is every 15 minutes, so ground a new fire lights stayed blank on the map till the next → `Memories.Witness` looks at once when ground never seen is in view
Revised (review): stealth and a sign's plainness divide the floor too → kept: the floor is for tiles, and a wolf on a dark diagonal or faint prints underfoot at night being missed is the dark's cost; the four tiles a step away still show every kind on them
Revised (review): `MinutesUntilTooDarkAt` ignores fires at the other tile → kept, as its own comment says: someone elsewhere cannot know how a fire there will be tended, and counting them would send NPCs to night work, which #659 decides
Follow-up: a remembered fire that goes out beyond a person's dark sight stays remembered as burning, its hours aged down, until the tile is seen again; whether a light going out is itself noticed is for #659
Revised: the sim change went in before its tests, as one piece → each new behaviour test is run against `origin/main` too, to show it red there
Revised: `NpcFireTests`, `StaleThreatTests` and `OneMemoryTests` put a person down at night on ground they never saw, and routes refuse unknown ground → they look about by day first (spec: night shrinks what you can see)
Revised: `ScentTests.APack_HasAQuarryHerdInStraightLineSight` stood at 22:00 → moved to day, since it tests the line and not the dark
Revised: `ScentTests.Caribou_SmellAPerson...` held that a whiteout in forest hides the next tile → it sees the next tile and not the one after (spec: a floor, always)
Revised: `SignNoticingTests` compared dark with day by when the prints were made, not read → both are read at the same age, at midnight and at noon
Revised: `SightTests.ACaveFloor...` saw three tiles down a cave at noon with no light → the floor is dark (`Map.IsDark`), so it sees the next tile, and three with fires on the floor
Revised: `NpcFireTests.FromAway_WithNoStarter...` wanted the person to forage for fuel two tiles from a 10 kg fire → its light now reaches them and they fell a tree there instead, which is fuel too, so the test takes either (criterion: work by a neighbouring fire's light)
Revised: the ticket's starting numbers were kept, none retuned: floor 1.5 tiles, campfire 4 tiles at 30 °F of heat (a 2 kg birch fire 3.5, a roaring one about 5), torch 2; the benches moved little
Revised: `fireGlow` took a reach for the day the Sim gave a lit radius → dropped, since that radius went to the darkness's pool and the glow is the look of the fire itself
Revised: #1171 landed on main and dims the ground under cover → merged; a tile under trees is seen by the dimmer light there, a dark site still by the open sky's, and the view's key takes the day's level rather than its share seen, since cover makes the brighter hours count too
Revised: #1171 makes wind burn a fire faster → the forecast of a neighbouring fire's light takes the wind at its pit
Revised: `darkness.test.mjs` held that a fire out of sight lights nothing on the page → the Sim's side sends no reach for one, so the rule and its test moved to `MapView` and `GameHostTests`, whose torch and fire assertions now read tiles in place of yes or no
Revised (review): "faint prints underfoot" above understates it: any prints underfoot in full dark are missed unless the ground is searched → kept, by the same scaling; so are a wolf or sabertooth on a dark diagonal, and a bear is noticed two tiles off
Revised (review): the forecast of the dark takes the longest single flame, where the light adds two flames up → kept: it errs dark by a sliver, only where two fires each fall just short
Revised (review): how a flame lights a tile was written in both `LightNow` and the forecast → `Firelight.LevelAt` is the one rule
