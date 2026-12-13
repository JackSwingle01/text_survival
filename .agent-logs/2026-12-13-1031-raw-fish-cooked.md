Last modified: 2026-12-13

# #1031: Raw fish is cooked like raw meat

Hypothesis:
- Changes: `RawFish` in `items.json` takes `"eatenRawFrom": "Critical"`, as `RawMeat` has since #1015. The rest of
  #1015's path reads the rule off content (`EatsRawNow`, `MealReq`, `ForTheFireKcal`, `ToCook`, `CookFor`,
  `KcalCookedPerKg`, the `cook_fish` recipe), so no code changes.
- Affects: a person holding raw fish below Critical food takes it to a fire; nothing in the sim makes raw fish yet
  (fishing is #62), so only scenes and tests that hand fish to someone.
- Stays green: NpcCooking, Content, Food*, EnumCatchAll, SaveFixture, CommentHygiene, the fast suite, lint.
- First red: `NpcCookingTests.AtNeed_AwayFromAFire_ItTakesItsRawFoodToTheFireItRemembers(RawFish)`: it ate the fish raw.
- Measurement: none; no bench makes raw fish, so `RAW_MEALS` would read the same before and after.
Seams (no user to agree them; chosen here): `NpcCookingTests`' meat scenes, made theories over meat and fish: away from
  a remembered fire at Need, and at Critical.
Decided: the fish case carries six 0.3 kg pieces where meat carries three: cooked fish is 1,400 kcal/kg against meat's
  2,500, and with three pieces the cooked fish falls short of a meal, so the design sends it gathering berries for the
  shortfall first (it did, and ate no raw fish). Six cook to a meal, so the scene tests the cooking alone.
Checked: `RawOf` maps Butcher and Hunt to `RawMeat` and PickUp to the pile's resource. Carcasses yield only `RawMeat`
  and small-game hunting yields meat; no leaf catches fish, because there is no fishing in the rebuild
  (`SiteWater.cs`: "Ice and Fish wait for ice holes and fishing"; `loot.json`: "there is no fishing gear or fishing
  yet"). A pile of fish maps to `RawFish` through PickUp. Nothing to change there until #62 adds a fishing leaf, which
  will need its own `RawOf` arm.
Checked: `CookFor(RawFish)` is `cook_fish` (12 min; `dry_fish` is a rack recipe, not in `FireRecipes`);
  `KcalCookedPerKg(RawFish)` = 1 × 1,400.
Review: by hand in this session.
