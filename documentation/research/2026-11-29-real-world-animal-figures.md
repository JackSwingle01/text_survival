# Real-world figures for animal behaviour (research, 2026-11-29)

Numbers from field studies and reviews for an animal-behaviour redesign (issue #382): how much food
a hectare holds and how fast it grows back, how much the grazers eat, how far caribou move in a day
and why, how often predators' hunts succeed, how fast and strong the animals are, and at what range
they sense one another. It extends `documentation/species-stats-research.md` (2026-11-21), which
already sources bodies, bite forces, top speeds of people, wolves and elephants, the energy model,
Mech's Isle Royale hunts, reindeer flight distances from people and grazers' intake per minute. Those
figures are cited here by section (§) rather than repeated.

**Scale.** A game tile is 100 m × 100 m, which is **1 hectare**, so every per-hectare figure below is
a per-tile figure. The walkable valley (about 50 km²) is about 5,000 tiles.

**Confidence tags** (the same as the earlier document):

- **V**: read in the primary source (or its abstract, table or data guide) during this session;
- **V2**: read in a review or book chapter that quotes the primary source; the primary was not read;
- **R**: recalled, or from a popular or unsourced summary; check before pinning a test to it;
- **D**: derived here, with the working shown.

## Short answer

- **Lichen is a decades resource; graminoids are a days-to-a-season resource.** Reindeer lichen
  stands hold up to about 7,000 kg dry matter (DM)/ha at climax, produce at most 175 kg/ha/yr, and
  take 7 years ungrazed to recover to a usable 1,000 kg/ha and 18 years to peak production. Sedges
  regrow within the season they are grazed, and the cost shows the next year.
- **Caribou move 1–3 km a day in late winter and 6–11 km a day in early winter and summer**, with
  migration and rut bursts above that. Snow pushes them out when it passes about 60 cm deep, or
  hardness about 50 g/cm² in the forest. Insects cut feeding time by about a quarter rather than
  speeding travel.
- **Most hunts fail.** Wolves kill in 10–49% of hunts on a herd and 1–56% of individual animals
  tested, depending on prey and season. Spotted hyenas and lions succeed in about a third and a
  quarter of hunts. A second hunter adds most of the benefit; beyond 3–4 wolves (elk) or 2 hyenas
  success stops rising.
- **Senses are long-range in the open.** Wolves notice a walking person at about 300 m and leave at
  250 m; reindeer flee people at 180–350 m (§2.3 of the earlier document); wolves smell moose at about
  275 m upwind and once at 2.4 km. Wind, noise and cover set the range more than the animal does.

---

## 1. Forage: standing crop, growth and regrowth

### 1.1 Reindeer lichen (*Cladonia* subgenus *Cladina*)

| Quantity | Value | Tag | Source |
|---|---|---|---|
| Climax stand (no grazing, about 80+ years after fire) | About 7,000 kg DM/ha. Over 8,000 kg/ha on Québec stands over 90 years old (as cited). | **V** | [Kumpula, Colpaert & Nieminen 2000, *Arctic* 53:152](https://pubs.aina.ucalgary.ca/arctic/Arctic53-2-152.pdf) |
| Grazed Finnish winter ranges, 1995–96 | Mean 349 kg DM/ha, range 38–1,272 across herding districts | **V** | Kumpula et al. 2000 |
| Peak annual yield | About 175 kg DM/ha/yr, from stands holding 2,600–2,800 kg/ha of living lichen. Others give 120–160 kg/ha/yr at about 1,200 kg/ha (Kärenlampi 1972, as cited). | **V** | Kumpula et al. 2000 |
| Relative growth | About 11% new biomass a year (Kärenlampi & Kytöviita 1988, as cited) | V2 | Kumpula et al. 2000 |
| Linear growth | Means of 4.7–5.1 mm/yr across 17 studies in 6 countries (*C. arbuscula/mitis* 4.7, *C. rangiferina/stygia* 5.1, *C. stellaris* 4.8); Seward Peninsula 5.0–5.4 mm/yr | V (abstract) | [Rangifer 2020 review of *Cladina* linear growth](https://septentrio.uit.no/index.php/rangifer/article/view/4636); Pegau 1968, *Arctic* |
| Recovery, ungrazed | 7 years to the 1,000 kg/ha a winter range needs; 9–28 years (mean 18) to peak production. A check against a measured site: predicted 12.5 years, actual about 15. | **V** | Kumpula et al. 2000 (a model fitted to post-fire regrowth, so likely optimistic for overgrazed ground) |
| Recovery after an overgrazing crash | Hagemeister Island, Alaska, reindeer removed 1993: 504 kg/ha (2003) to 795 kg/ha (2015), about +24 kg/ha/yr. Grazeable biomass back in 34–41 years; climax in 71–400 years by model. St Matthew Island lichens were 6% of an ungrazed island's at 22 years and 12% at 41 (Klein, as cited). | **V** | [Walsh & Goward 2021, *Rangifer* 41](https://septentrio.uit.no/index.php/rangifer/article/view/5340) |
| Carrying capacity | At the 1,000 kg/ha condition level, winter density should not exceed 5–7 reindeer/km² of lichen range | **V** | Kumpula et al. 2000 |
| Use by cratering | Caribou dig a crater in a given patch of snow at most twice; after that the trampled snow is too hard and they move to undisturbed snow | **V** | [Pruitt 1959, *Arctic* 12:158](https://pubs.aina.ucalgary.ca/arctic/Arctic12-3-158.pdf), summary point 6 |

### 1.2 Graminoids (sedge, cotton-grass, grass) and shrubs

| Quantity | Value | Tag | Source |
|---|---|---|---|
| Tundra net primary production (Toolik Lake, 1982), excluding fine roots | Heath 37, wet sedge 99, tussock 278, shrub 475 g/m²/yr, so **370, 990, 2,780 and 4,750 kg DM/ha/yr**. Including estimated roots: 140, 200, 430, 780 g/m²/yr. These include mosses and stems, so the edible graminoid share is smaller. | **V** | [Shaver 2013, ORNL DAAC NPP_TLK guide](https://daac.ornl.gov/NPP/guides/NPP_TLK.html), from Shaver & Chapin 1991, *Ecol Monogr* 61:1 |
| Seasonal timing (northern Yukon calving grounds) | New graminoid biomass peaks by about 25 June, forbs by 5 July, deciduous shrubs after 12 July; most vegetation change falls between 4 and 24 June | **V** | [Russell, Martell & Nixon 1993, *Rangifer* Special Issue 8](https://septentrio.uit.no/index.php/rangifer/article/download/1057/1010) |
| Regrowth after grazing (*Eriophorum vaginatum*) | One simulated caribou grazing episode had no effect on that season's shoot production, but cut the next year's growth (Grogan & Zamin 2018). Tillers survive 100% leaf removal every 10 days for 50–75% of their 3–4-year life; after two seasons of that, new-tiller biomass is 75% lower, and it is restored after one season of rest (Archer & Tieszen 1983). | **V** (abstracts) | [Grogan & Zamin 2018, *Oecologia* 186:151](https://www.queensu.ca/terrestrial-ecosystem-ecology/sites/teelwww/files/uploaded_files/Publications%20and%20Outreach/Grogan%20and%20Zamin%20Eriophorum%20response%20to%20herbivory%20X%20N%20%20Oecologia%202018.pdf); [Archer & Tieszen 1983, *Oecologia*](https://ag.arizona.edu/research/archer/publications/refereed_journal_articles/Archer-Tieszen_1983_Oeco.pdf) |
| Grazing raises grassland production | Yellowstone grasslands grazed by elk and bison produced 48% more above ground than exclosures; grazers remove 13–49% of production depending on which species dominates | V2 | Frank & McNaughton 1993, *Oecologia* 96:157; Frank et al. 2016, *Ecosphere* (both via search summaries) |
| *Carex aquatilis* | Less sensitive to defoliation than *Eriophorum* (larger reserves below ground) | V2 | Chapin & Slack, as cited in search summaries |
| Willow browse | No kg/ha figure found this session; Alaskan surveys measure current annual growth from twig diameters (ADF&G, Paragi et al. 2015, *Alces* 51; Seaton et al. 2011, *Wildl Biol* 17:55) | — | gap |

### 1.3 Fungi

| Quantity | Value | Tag | Source |
|---|---|---|---|
| Mushroom standing crop, southwestern Yukon boreal forest, 1993–2007 | Mean **24 kg/ha wet weight**, 0–117 kg/ha between years (coefficient of variation 143%); one crop a year, peaking in the first two weeks of August; predicted by June rain of the year and May rain of the year before (R² = 0.85); a big year is never followed by another | **V** (abstract) | [Krebs, Carrier, Boutin, Boonstra & Hofer 2008, *Botany* 86:1497](https://openpolar.no/Record/crcansciencepubl:10.1139%2Fb08-094/Description) |
| Dry matter | Fresh mushrooms are about 90% water, so 24 kg wet ≈ 2–3 kg DM/ha | D | — |
| Use by caribou | Highly sought when present; 10–25% of caribou diets in season, up to 45% reported; most eaten late summer to mid-autumn | V2 (scanned table, partly garbled) | 1992 *Great Basin Naturalist* review of fungi in cervid diets |

### 1.4 Herbivore density the mammoth steppe carried

Zimov et al. counted skeletons in the Duvanniy Yar permafrost (Kolyma, 42,000–13,000 BP) and derived
average densities **per km²** of 1 mammoth, 5 bison (3 t), 7.5 horses (3 t), 15 reindeer (1.5 t),
0.25 lions and 1 wolf: about 10.5 t of herbivores per km², close to an African savanna (**V**,
[Zimov et al. 2012, *Quat Sci Rev* 57:26](https://pleistocenepark.de/wp-content/uploads/2020/11/Mammoth-steppe-a-high-productivity-phenomenon.pdf);
the method is debated, see [PMC8217226](https://pmc.ncbi.nlm.nih.gov/articles/PMC8217226)). On
Wrangel Island in the Holocene, mammoths alone ate an estimated 1/9 to 2/9 of the forage. Today's
reindeer in the Kolyma lowland are about 1 per km² (60 kg/km²); semi-wild horses on the best meadow
reach 30 per km².

**For the 50 km² valley (D):** about 50 mammoths, 250 bison, 375 horses, 750 reindeer, 50 wolves and
12 lions at the Pleistocene average, or about 50 reindeer at today's Kolyma density.

## 2. Daily intake

The earlier document (§4.1) gives intake per minute of feeding and feeding hours for bison, caribou,
megaloceros, mammoth and hare. These add daily totals.

| Species (proxy) | Daily intake | Tag | Source |
|---|---|---|---|
| Reindeer, winter | 2–5 kg of lichen a day (Gaare & Skogland, as cited) | V2 | Kumpula et al. 2000 |
| Reindeer, summer | Intake rises linearly with standing crop for every forage type except forbs, which are eaten fast even when scarce; lichen bite rate falls as intake rises | V (abstract) | Trudell & White 1981, *J Appl Ecol* 18:63 |
| Moose (megaloceros proxy), summer cows of 414–463 kg | **19.4–24.8 kg DM/day**, about 5% of body mass; falls 39% as daily temperature rises from 6 to 19 °C (280 to 176 g/kg^0.75/day). Peak intake rate 26 g DM/min (Shipley & Spalinger 1992); foraging 9.9–10.5 h/day (as cited). | **V** | [Shively, Crouse, Thompson & Barboza 2019, *PLoS ONE* 14:e0223617](https://pmc.ncbi.nlm.nih.gov/articles/PMC6785127/) |
| Moose, winter | Lower (moose cut intake in winter); no figure read this session | — | gap |
| Elephant (mammoth proxy) | 1–2% of body mass as DM a day (wild Asian adults 1.5–1.9%, Sukumar 1989); 12–19 hours a day feeding; feeding took 60% of daylight in a Nilgiri field study. A 5 t mammoth: 50–100 kg DM a day (D). | V2 | San Diego Zoo fact sheets ([African](https://ielc.libguides.com/sdzg/factsheets/african_elephant/diet), [Asian](https://ielc.libguides.com/sdzg/factsheets/asianelephant/diet)); Thai camp study citing Sukumar 1989 |
| Bison | About 2% of body mass a day; see the earlier document §2.4, §4.1 | — | — |

**Per tile (D).** A 1 ha tile of grazed lichen range (349 kg/ha) holds about 100 reindeer-days of
lichen at 3.5 kg a day, if all of it could be dug out; at the 175 kg/ha/yr peak yield a tile
regrows about 50 reindeer-days a year. A wet sedge tile grows about 990 kg/ha a season, about 40
moose-days at 22 kg a day, but only during the 6–10 week growing season.

## 3. Caribou movement when not migrating, and its causes

### 3.1 Daily distances

| Herd, season | Distance | Tag | Source |
|---|---|---|---|
| Boreal woodland caribou, James Bay lowlands, monthly means of 9 collared animals (2005), straight-line between daily satellite fixes | Jan 3.1, **Feb 1.3, Mar 1.5**, Apr 7.4, May 1.9, Jun 3.0, Jul 2.4, Aug 3.4, Sep 3.1, Oct 8.2, **Nov 10.9**, Dec 7.6 km/day. Early-winter maxima 8–10 km/day, against 2.5 km/day in northwestern Ontario. | **V** | [Hazell & Taylor, 12th North American Caribou Workshop (2008), *Rangifer* Special Issue](https://septentrio.uit.no/index.php/rangifer/article/download/1991/1852/7476), Table 6 |
| Fortymile herd, Alaska, winter, hourly fixes | 260 m/h, **6.2 km/day**; faster in daylight and twilight than at night. The fix interval changes the estimate: coarse fixes undercount. | V2 (abstract via search) | Rangifer 2005, Fortymile winter movement ([DOAJ](https://doaj.org/article/b325a38ba0284a2f86c7946f715d677c)) |
| Porcupine herd, summer 1985 | Mean **10.9 km/day** (range 1.5–21.2); 8.9 km/day after 18 July in an area with fewer mosquitoes; **4–5 km/day** even inside an insect-relief region | **V** | Russell, Martell & Nixon 1993 |
| Porcupine herd, cows around calving (instantaneous scans) | 0.20–0.25 km/h at calving, 0.25–0.97 pre-calving, 0.4–1.0 in the post-calving movement period | **V** | Russell et al. 1993, Table 3.17 |
| Nelchina herd, Alaska | Fastest in summer, peaking in July; slowest January–March. Annual totals of 1,368–2,132 km a year (about 3.7–5.8 km/day averaged, D). | V2 | [NPS summary of Joly 2025, *Animals* 15:1453](https://www.nps.gov/articles/000/caribou-migration-factors.htm) |
| Wolves, boreal Alberta, GPS | Median 17.7, mean 19.7 km/day | **V** | [Spangenberg et al. 2019, *Ecosphere*](https://www.zoology.ubc.ca/let/pdfs/Spangenberg_et_al-2019-Ecosphere.pdf), Fig. 1 |

### 3.2 What makes them move

| Driver | Effect | Tag | Source |
|---|---|---|---|
| **Snow depth, hardness and density** | Caribou leave snow above thresholds of about **60 cm deep**, hardness about **50 g/cm² in forest** (500 on lakes) and density about **0.20** (0.25–0.30 on lakes), and move until they find softer, lighter, thinner snow. Concentrations sat on forest snow 19–59 cm deep (mean 45), hardness 6.5–60 g/cm²; areas with no caribou had snow up to 82 cm and hardness to 7,000 g/cm². The tolerated hardness rises as the winter goes on. | **V** | Pruitt 1959, Table 1 and summary |
| Snow, behaviour | In a bad snow year caribou dug fewer, larger craters, spent 25% of crater time pawing (5% in a mild year) and 63 s searching between craters (18 s mild); they lay more and moved less. Digging a crater costs 118 J a stroke in light snow and 219 J in crusted snow (Fancy & White 1985, earlier document §2.3). | **V** | Russell et al. 1993 |
| Snow and temperature, Nelchina | Shallower snow and warmer temperatures went with more movement | V2 | Joly 2025 via NPS |
| Snow by habitat | In mountainous boreal forest caribou avoided deep snow; on tundra snow depth did not trigger avoidance | V2 | Movement Ecology 2021 (Arctic Alaska), via search summary |
| Crust | A rain crust over deep snow that holds wolves (foot loading about 103 g/cm²) but not deer (211–1,124 g/cm²) or other ungulates lets wolves make multiple kills in a night | **V** | [Mech & Peterson 2003, in *Wolves: Behavior, Ecology, and Conservation*](https://www.docgordillopetnutrition.com.ar/wp-content/uploads/bibliografia/Mech_2003_Wolves_Behavior_Ecology_and_Conservation_Cap_4.pdf), pp. 138, 142 |
| **Insects** | When mosquitoes or oestrid flies were active, Porcupine caribou fed 33% of the time against 45%, stood 28% against 12%, and fed 14% less intensely; groups grew denser; they moved to higher, windier ground. Measured travel speed did not rise significantly (1.6 against 0.6 km/h, not significant), but time spent moving did. Other studies (Curatolo 1975, Fancy 1983, Dau 1986) did find faster travel under mosquito harassment. | **V** | Russell et al. 1993, Table 4.5 and discussion |
| Insect weather | Mosquitoes were scored active at wind ≤ 6 m/s or temperature ≥ 7 °C; oestrids at wind ≤ 9 m/s or ≥ 13 °C (Russell 1993). A 2026 Porcupine-herd model: both insects limited below 10 °C; mosquitoes also limited above 22 °C and above 7 m/s wind. | V / V2 | Russell et al. 1993; [USGS 2026](https://www.usgs.gov/publications/improving-predictions-insect-harassment-barren-ground-caribou-arctic) |
| **Forage** | Herds move to the latest snowmelt and the freshest green (Eriophorum flowers, then willow); in late June bull bands moved fastest as the diet switched to young willow. Winter movement is slowest on the lichen ranges. | **V** | Russell et al. 1993 |
| Group size | Bigger groups moved more | V2 | Joly 2025 via NPS |
| **Predators** | Caribou space out, calve on ridges, in swamps or far from wolf routes; barren-ground cows migrate hundreds of km to calving grounds with few wolves; about 85% of Denali calves are born within 2 weeks, and in mild years nearly all wolf predation on calves falls in those 2 weeks. Calves are rarely killed after about a month old. | **V** | Mech & Peterson 2003, pp. 136–142 |

## 4. Hunting success

### 4.1 Wolves

Mech & Peterson's table 5.3 (**V**, Mech & Peterson 2003, p. 137) is the best single compilation.
Success "based on hunts" counts one attack on a herd as one hunt; "based on individuals" counts each
animal tested. Overall: **10–49% of hunts, 1–56% of individuals.**

| Prey, place, season | Hunts | Individuals | Kills | % of hunts | % of individuals | Original |
|---|---|---|---|---|---|---|
| Moose, Isle Royale, winter | — | 77 | 6–7 | — | 8–9 | Mech 1966 |
| Moose, Isle Royale | — | 38 | 1 | — | 3 | Peterson 1977 |
| Moose, Kenai | — | 38 | 2 | — | 5 | Peterson et al. 1984 |
| Moose, Denali | — | 389 | 23 | — | 6 | Haber 1977 |
| Moose, Denali | 37 | 53 | 7–14 | 19–38 | 13–26 | Mech et al. 1998 |
| Deer, Ontario | — | 35 | 16 | — | 46 (biased up) | Kolenosky 1972 |
| Deer, Minnesota | — | 60 | 12 | — | 20 | Nelson & Mech 1993 |
| **Caribou, Denali, winter** | — | 16 | 9 | — | 56 (minimum-biased) | Haber 1977 |
| **Caribou, Denali** | 26 | 303 | 4 | **15** | **1** | Mech et al. 1998 |
| **Caribou, Denali, summer** | 110 | 1,934 | 54 | **49** | 3 | Haber 1977 |
| Dall sheep, Denali | 18 | 186 | 6 | 33 | 3 | Mech et al. 1998 |
| Bison, Alberta, winter | 31 | — | 3 | 10 | — | Carbyn et al. 1993 |
| Bison, Alberta, summer | 86 | — | 28 | 33 | — | Carbyn et al. 1993 |
| Elk, Yellowstone, winter | 102 | 1,532 | 21 | 21 | 1 | Mech et al. 2001 |

Further wolf figures:

| Quantity | Value | Tag | Source |
|---|---|---|---|
| Group size, elk | Success rose with pack size up to about **4 wolves** (attacking and killing) or 3 (selecting a target), then levelled off. Below the threshold each extra wolf raised the odds of attacking, selecting and killing by 45%, 43% and 44%. The plateau is free riding: wolves with less at stake held back. | **V** | [MacNulty, Smith, Mech, Vucetich & Packer 2012, *Behav Ecol* 23:75](https://www.wolf.org/wp-content/uploads/2013/08/326nonlineareffectsgroupsize.pdf) |
| Lone wolf | About 2% chance of killing an adult elk alone, practically none against an adult bison; bison success keeps rising to about 13 wolves (earlier document §2.2) | **V** | [MacNulty, NPS *Yellowstone Science* 24](https://www.nps.gov/yell/learn/ys-24-1-understanding-the-limits-to-wolf-hunting-ability.htm) |
| Capture to kill | Wolves killed elk in **81%** of captures (biting and restraining) but bison in only **20%** (517 elk and 134 bison encounters) | **V** | [MacNulty, Mech & Smith 2007, *J Mammal* 88:595](https://www.wolf.org/wp-content/uploads/2013/09/287apropsedethogram.pdf) |
| Abandonment | Isle Royale: of 131 moose detected, 77 were tested; 54 were never tested (41%). Wolves quit a moose holding a 100 yd lead for 10–15 s; 24 moose that stood were never killed (earlier document §2.2). | **V** | Mech 1966 |
| Season | Most measurements are from winter, when large prey are most vulnerable; deep snow and crust raise success | **V** | Mech & Peterson 2003 |
| Hunter age and size | Best hunters are 2–3 years old; ability declines with age (predatory senescence); among wolves of one age, smaller ones hunt worse, since mass is needed to topple an elk 2–6 times heavier | V (summary) | MacNulty, NPS *Yellowstone Science* 24 |

**How wolves select prey** (**V**, Mech & Peterson 2003, table 5.4 and text). Wolves take calves,
fawns and old animals most often; animals in poor condition, lighter, diseased, parasitised (hydatid
cysts, winter ticks), injured or abnormal; males around the rut; and offspring of malnourished
mothers or grandmothers. Aggressive individuals and offspring of older parents are taken less.
Selection is mostly mechanical: each chase tests the animal, and the ones not alert, fleet, strong
or aggressive enough are caught. Some is active: filmed wolves coursed through an elk herd at
restrained speed, picked out one with an arthritic knee and ran it down (Landis 1998), and borzoi
dogs detected and targeted inferior members of herds (Sokolov et al. 1990).

### 4.2 Spotted hyenas (cave hyena proxy)

| Quantity | Value | Tag | Source |
|---|---|---|---|
| Overall | About one-third of hunts succeed; they kill 43–95% of what they eat, depending on the population | V2 | [Smith & Holekamp 2023, ch. 5, "Hunting success in the spotted hyena" (Springer)](https://www.jenniferelainesmith.com/uploads/3/8/4/1/38419411/smith___holekamp_hunting_strategies_of_spotted_hyenas_cover.pdf), citing Holekamp et al. 1997, *J Zool* 242:1 |
| Group size | Wildebeest calves: lone 15%, pairs 23%, three or more 31% (Kruuk 1972, Serengeti). Masai Mara: a second hunter raises an individual's chance of a kill by about 20 percentage points; more hunters add nothing significant (Holekamp et al. 1997). Two or more adults are 25–35% more successful than solo hunters across studies. Kalahari (Mills 1990): no change with group size on gemsbok and wildebeest. | V2 | Smith & Holekamp 2023 |
| Who hunts alone | Over 75% of 272 Masai Mara hunts were by lone hyenas; zebra was the only common prey usually hunted in groups. Adult zebra, buffalo and giraffe are taken only in groups. | V2 | Holekamp et al. 1997, via search summary and Smith & Holekamp |
| Cost of group hunting | Pairs drew about two more competitors within 5 minutes and over six within 10; lone hunters mostly fed alone. Mean feeding group 8, up to 56. | V2 | Smith et al. 2008, *Anim Behav* 76, via Smith & Holekamp |
| Learning | Juveniles cannot catch small mammals until about 9 months and are not competent adult hunters until 5–6 years | V2 | Holekamp et al. 1997, via Smith & Holekamp |
| Chase speed | To 50–60 km/h (Kruuk 1972) | V2 | Smith & Holekamp |
| Prey availability | Success rises when migratory wildebeest and zebra arrive | V2 | Smith & Holekamp |

### 4.3 Lions (cave lion proxy) and other cats

| Quantity | Value | Tag | Source |
|---|---|---|---|
| Group vs solitary | Serengeti: groups 82 kills in 273 hunts (**30%**), solitary lions 37 in 249 (**15%**) (Schaller 1972) | V2 | [Creel et al. 2026, *Anim Behav* 234:123504](https://cronfa.swansea.ac.uk/Record/cronfa71349/Download/71349__36526__06bbeff3f27d4a20930d825504b7f6fd.pdf) |
| Group size | Etosha: success rose significantly from 1 to 7 lions for each of the 5 main prey species (Stander & Albon 1993); individuals free-ride in large groups, and cooperation is commonest on large, difficult prey (Scheel & Packer 1991). Prides with fewer than five hunters rarely kill buffalo. | V2 | Creel et al. 2026 |
| Overall by place | Kalahari about 38% (Eloff 1984), Serengeti about 23% (Schaller 1972), Etosha about 15% (Stander) | R | [San Diego Zoo fact sheet](https://ielc.libguides.com/sdzg/factsheets/lions/diet) |
| By prey | Etosha zebra about 11%, wildebeest about 30% | R | non-academic summary; check Stander 1992 |
| Speed edge | Collared lions and cheetahs were about 38% faster than their usual prey (zebra, impala), with 37% more acceleration and 72% more deceleration; 5,562 high-speed runs | V (abstract) | Wilson et al. 2018, *Nature* 554:183 |
| Cave lion diet | Individual specialists: some mostly on reindeer, some on young cave bears; isotopes do not overlap cave hyenas' | V2 | Bocherens et al. 2011, *Quat Int* (abstract via search) |

### 4.4 Kill success used in models

A wolf–caribou encounter model used a kill probability of **0.45 per caribou group encountered**
(sensitivity runs at 0.25 and 0.65), "in the range of" Haber 1977, a 1.3-day handling time after a
kill, and survivors fleeing 4 km (**V**, Spangenberg et al. 2019). These are modelling choices, not
measurements.

## 5. Natural weapons, bodies and speeds

The earlier document holds bite forces (Wroe 2005: lion 1,768 N, *Smilodon* 976, spotted hyena 773,
brown bear 751, wolf 593 N), reach, human spear and atlatl figures, and the energy model's speeds.
This section adds Garland's compilation, which the earlier document listed as unread (§7).

**Garland 1983, Table I** (**V** for what the table says, [Garland 1983, *J Zool* 199:157](https://biologyfiles.ucr.edu/people/faculty/Garland/Garl1983_JZL.pdf)).
Method codes: T timed, S speedometer of a pursuing vehicle, E estimated, F filmed, U unknown. Garland
warns that most large-mammal values are car-speedometer readings and some (bears, big cats) are
anecdotal. Across 106 mammals maximal speed peaks near 119 kg body mass.

| Species | Mass kg | Max speed km/h (m/s) | Method | Original |
|---|---|---|---|---|
| Reindeer/caribou *Rangifer tarandus* | 120 | 80 (22) | U | Gambaryan 1974 |
| Red deer/elk *Cervus elaphus* | 300 | 72 (20) | S | Cottam & Williams 1943 |
| Horse *Equus caballus* | 400 | 70 (19.4) | T | McWhirter & McWhirter 1980 |
| Kulan *Equus hemionus* | 260 | 70 (19.4) | S, F | Andrews 1933; Gambaryan 1974 |
| Hare *Lepus europaeus* / arctic hare | 4 / 4.6 | 72 / 64 | U | Bourlière 1964; Van Gelder 1969 |
| Spotted hyena | 65 | 65 (18) | U | Bourlière 1964 |
| Wolf | 40 | 64 (17.8) | S, E | Mech 1970 |
| Lion | 150+ | 59 (16.4) | E | Schaller 1972 |
| Bison | 900 | 56 (15.6) | U | Fuller 1960 |
| Moose | 450 | 56 (15.6) | S | Cottam & Williams 1943 |
| Grizzly bear | 300 | 48 (13.3) | S | Breland 1963 |
| Human | 70 | 40 (11.1) | T | Hill 1950; McWhirter 1980 |
| African elephant | 6,000 | 35 (9.7) | see text | — |
| Asian elephant | 4,000 | 26 (7.2) | U | Wood 1972 |

The 80 km/h for caribou and 64 km/h for wolves are higher than the earlier document's chosen 16 and
14 m/s; the caribou figure has no stated method. The elephant measured by Hutchinson et al. 2003
(6.8 m/s, earlier document §2.7) is better than either table value.

| Weapon | Value | Tag | Source |
|---|---|---|---|
| Horse kick | Highest measured on an instrumented stable wall 8,722 N (impulse 131 N·s); 90% of kicks below 1,924 N; provoked horses kick harder and more often | R (search summary of an SLU study; not opened) | Swedish University of Agricultural Sciences, kick-force study (Biosystems Engineering) |
| Moose kick | Many wolf skulls from a control programme had injuries "probably inflicted by severe blows from moose"; no force measured | V2 | Alaska Fish & Wildlife News, via search |
| Bison | Injuries to people are mostly blunt trauma (broken bones, crushed organs) more than horn punctures; no force measured | R | news reports quoting physicians |
| Antler, horn blows | No measured force found | — | gap |

## 6. Senses: detection distances

| Sense, who detects whom | Distance | Conditions | Tag | Source |
|---|---|---|---|---|
| Wolves notice a walking person | Mean alert distance **293 m** (SE 13); first trial of the day 324 m, later trials 264 m | Alert distance was driven mainly by how detectable the person was: wind and noise | V2 (abstract/summary) | [Wam, Eldegard & Hjeljord 2014, *Eur J Wildl Res*](https://link.springer.com/10.1007/s10344-014-0841-0) |
| Wolves flee a person | Mean **248 m** (SE 11, range 35–488); did not habituate over repeated trials; pups nearby mattered most | — | V2 | Wam et al. 2014 |
| Wind and cover, wolves | Wolves downwind of the person fled at significantly greater distances than upwind ones; wolves in denser cover fled later or not at all | — | V2 | [Frontiers in Ecol Evol 2022, wolf responses to approaches](https://www.frontiersin.org/articles/10.3389/fevo.2022.792916); Swedish pilot study (SLU) |
| Wolves smell moose | Most found within 275 m upwind; some 115 m downwind or 180 m crosswind; once about 2.4 km; 29 of 160 moose within range never found | — | **V** | Mech 1966 (earlier document §2.2) |
| Wolves smell prey, popular figure | 2.5–2.8 km | favourable wind | R | popular sites; no primary found |
| Wolves see caribou | Models assume 0.5–1 km (DeMars et al. 2016 used 1 km for calves) | boreal forest | D (modelling assumption) | Spangenberg et al. 2019 |
| Caribou watch a wolf | A band of 15 stood watching a wolf at 75 yd (69 m) without fleeing | Denali | R (via search snippet) | Murie 1944, *Wolves of Mount McKinley* |
| Caribou/reindeer flee people | 180–351 m in the open by season; wild forest reindeer 192 m; larger groups flee later (earlier document §2.3) | — | **V** | Reimers et al. 2006 |
| Svalbard reindeer, predator vs person | Alert, flight-initiation and escape distances were 1.6×, 2.5× and 2.3× longer for a person disguised as a polar bear than for one in dark hiking clothes | — | V (abstract) | Reimers & Eftestøl 2012, *Arct Antarct Alp Res* 44:483 |
| Caribou, the person's look | Flight distance was greater for a person in black than in tan; walking and crawling did not differ; greatest in the two weeks of calving | — | V (abstract) | [Memorial University thesis on caribou flight](https://research.library.mun.ca/8448/1/thesis.pdf) |
| Reindeer night vision | In winter the tapetum turns from gold to deep blue, with significantly higher retinal sensitivity at the cost of acuity, thought to help detect moving predators in the polar night. Reindeer eyes pass ultraviolet (Hogg et al. 2011). | — | V (abstract) / R | [Stokkan et al. 2013, *Proc R Soc B*](https://pubmed.ncbi.nlm.nih.gov/24174115/) |
| Howls | Captive-elicited howls recorded and identified up to 3 km; human-audible replies to simulated howls triangulated at 0.96–1.76 km (mean 1.41 km). Popular claims of up to 10 miles in open terrain are unsourced. | — | V2 | bioacoustics studies via search summary (2016; Wisconsin triangulation) |
| Human vision | Daylight resolution about 1 arcminute, so a 1.5 m animal is resolvable to about 5 km (D) and noticeable as a moving shape at well over 1 km in open country (D); at night foveal acuity is lost, and dark adaptation takes most of its effect in 5 minutes and is complete in about 45 | — | R / D | general visual physiology |
| Weather | Falling snow strips scent from the air and fresh snow deadens sound; wolves move less during snowfall, perhaps because it lowers hunting success | — | V (qualitative) | [Droghini & Boutin 2018, *PLoS ONE*](https://pmc.ncbi.nlm.nih.gov/articles/PMC6209196/) |
| Cover and groups | The early-warning benefit of a group shrinks in forest; larger, fewer groups are found less often by sight | — | V2 | caribou spacing papers via search |

## 7. What this suggests for the redesign (D)

- **Two clocks for forage.** Graminoid and shrub tiles can regrow on a days-to-weeks clock within
  the summer and reset each spring, with heavy grazing lowering next year's growth. Lichen tiles
  need a years clock: a grazed-out tile (under 350 kg/ha) takes about 7 game years to be worth
  cratering again and about 18 to peak. If a game year is short, lichen depletion is effectively
  permanent within a run; that is true to life and gives herds a reason to shift range.
- **Caribou wander 1–10 km a day.** That is 10–100 tiles a day: slow in late winter (about 15
  tiles), fast in early winter and summer. The valley is about 7 km across, so a herd crosses it in
  a day or two when it is moving and stays for days when it is not.
- **Snow above 60 cm or a crust moves herds and helps wolves.** Hardness and density thresholds
  give a snow model a direct behavioural hook.
- **Insects cost feeding time** (a quarter of it) and push herds to wind and high ground, rather
  than adding speed.
- **Hunt success should depend on prey, season and group size**, plateauing at 3–4 wolves or 2
  hyenas, and most encounters should end without an attack: 41% of moose detected were never
  tested.

## 8. Not found, or weak

- Willow and other browse production in kg/ha (the ADF&G browse papers hold it; not read).
- Winter moose intake; caribou summer intake in kg/day (Trudell & White 1981 has it behind JSTOR).
- Measured antler, horn and moose-kick forces. The horse kick figure is from a search summary only.
- Measured sustained speeds for caribou, bison and horse; the earlier document's endurance speeds
  remain derived.
- Absolute lion and zebra speeds from Wilson et al. 2018 (paywalled; only the ratios were read).
- Distances at which ungulates see, hear or smell wolves (as opposed to people), and at which people
  see or hear animals. No field study was found; Murie's 75 yd is a single observation.
- The mammoth-steppe density (Zimov 2012) is one site's skeleton count and is debated.
- Holekamp et al. 1997's per-prey success rates, and Stander's Etosha per-prey rates, were read only
  through secondary sources.
