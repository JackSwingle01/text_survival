# Make camp in the dock while there is no camp (#1134)

## Hypothesis
`make_camp` reaches the page as a `build` verb in `v.make`, and `renderMake` lists builds last, under
"You can make" and the long "Other recipes". The dock's Camp button needs `campFeatures(v)`, a shelter,
rack or cache with a menu, so a tile with no camp shows no camp verb at all. The page can find the verb by
`make.recipe === 'make_camp'`, as `shots.mjs` already does, so `MakeDto` needs no new flag. In the dock's
Camp slot: the Camp button if camp features exist; otherwise Make camp, with the recipe's work minutes,
when it is offered and `place.camp` is false. The scripted scene `start` already walks to the tile beside
and builds from Make; it gets a step that presses the dock's Make camp.

## Revised
- Scout and adversarial design-review sub-agents skipped: two edits in one page function, the ticket
  names the seam and the lookup, and steady's scene plays the change on every viewport.
- The dock shows Make camp only when `place.camp` is false as well as no camp features: at your own camp
  with no shelter the verb is offered but refused as "already your camp", and a refused button there
  says nothing useful.
- The dock button's subtitle is the recipe's work minutes, not `verbTime`, which says "until done" for
  every make.
- The steady run's Make camp did not finish: `TileSheet.Cause` had no arm for `OpinionCause.GaveMe` or
  `GaveWhatINeeded`, added by #847, so a tile sheet with Sura on it threw and stopped the work. That is a
  bug on main. Fixed it here, test first (`A_person_you_gave_to_names_the_gift`), because it blocked
  the criterion "pressing it makes the camp".
- "Build here" goes first among the lists, under the selected recipe's sheet, not above that sheet.
  With it above, the sheet a press on a recipe opens sat under a dozen mostly refused build rows, out of
  sight. "Above the recipe lists" in the ticket holds either way.
- The scene's later `build` step pressed Make camp from the Make drawer; once the dock has made the camp
  nothing in Build here can be pressed on that tile, so the step became `press?` and no longer matches
  "Make camp".
- Once the camp is made on the new tile the dock shows no Camp button: its bedding is not a camp
  feature. That is how it behaves today, so it stays as it is.
- The `camp-made` shot state now presses the dock's Make camp and fails when no camp results, where it
  ran the verb by id before.
- Review: kept `!v.place.camp` over reading the verb's refusal, since a refusal for another reason
  should show in the dock with its reason; kept the dock's own subtitle over changing `verbTime`, which
  every make button shares. Took out history from two comments.

## Evidence
- Node suites: 259 pass. `shots.mjs --run`: staff made, save restored.
- `shots.mjs --steady --scene start`, every viewport: no red step; the dock's Make camp is pressed.
- Host.Tests fast suite: 217 pass.

## Follow-ups
- After Make camp, the new camp has only its bedding, not a camp feature, so the dock's Camp slot
  is empty until a shelter, rack or cache is built. A Camp button for a bare camp is a design call.
