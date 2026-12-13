Last modified: 2026-12-13

# #1051: Clothing warmth bar: bring back the old web game's orange bar

Hypothesis:
- Changes: Sim `Body` (the clothing's heat capacity named once, for the view), Host `Dto.cs` (`ClothingHeatDto` on `BodyDto` and `MemberDto`), `ViewBuilder`, `BandHost`, page `main.js`, `tile-menu.js`, `band.js`, `util.js`.
- Affects: the Temperature panel (a new bar under the body bar; the `Clothing X clo` row stays), the tile menu's person view, the Tribe page's person entries. The sim's numbers do not change.
- Stays green: GoldenTests and SurvivalTests (the capacity's formula only moves), GameHostTests, BandHostTests, the node suites.
- First red: a GameHostTests view test fails to compile on `view.Body.ClothingHeat`.

Revised: scouted inline instead of by a sub-agent: the change is a DTO field and three drawings, and the blast radius fit in a few greps → no scout agent.
Revised: the Tribe page loads the full Material Symbols font from Google, not a subset, so `apparel` needs no font change → none made.
Revised: the store reaches two DTOs, the body's and the band member's → one `ClothingHeatDto(Pct, CapacityF)` both carry, and one `clothingHeld` in util.js words the tooltip for all three drawings.
Revised: the `cold` scenario's shivering, hypothermic body fills the store as its core climbs back, so it shows no drain → the drain shot is `clothing-cold` on `winter`, a body at its setpoint in 31°F air; both new `shots.mjs` states wait three times and open the bar's tooltip.
Revised: `shots.mjs` has no state for the Tribe page at dawn or for a person's panel in the tile menu → shot both with a throwaway CDP script outside the repo, not a new mode.
Follow-up: the CLI's `status` prints `clothing: X clo` and not the heat store; left as it is, so the CLI's output and the fingerprint stay unchanged.
