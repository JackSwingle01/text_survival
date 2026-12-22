# Three confirmed bugs: the pre-dawn fuel ask, a gift on the person sheet, events after a load (#1082 in part)

Hypothesis:
- Changes: `AskableJobs.NightHours`, `TileSheet.Cause` and Host's enum switches, `Mind` and `Deciding.Drop`
- Affects: the default fuel ask after dark, the person sheet's causes, the save format (a mind's passed-over needs)
- Stays green: `JobTests`, `ProposalTests`, `TileSheetTests`, `NpcNeedTests`, `SaveTests`; the world plays the same
- First red: `JobTests.TheDefaultFuel_IsForWholeNights_WheneverItIsAsked` fails on "Ask for a positive amount"; `TileSheetTests.A_person_you_gave_to_carries_each_gift` on "Actual value was GaveMe"; `CompanyTests.ANeedPassedOver_IsNotToldAgain_AfterASaveAndLoad` on a second NeedDropped
Revised: `GoalOf` with no amount returned 0 rather than throwing; the throw is in `Ways`, which passes the amount → the fuel test reads `Ways`, the menu's path
Revised: `Decision.Dropped` would be a second copy of what the mind now saves → dropped from `Decision`; `BladeWearTests`, `CompanyTests`, `NpcNeedTests` and `NpcFireTests` read `Mind.PassedOver`
Revised: every enum switch in Host already named its values but four → CS8509 is an error for all of Host, and `EnumCatchAllTests` reads Host too, with no new exception
Follow-up: the CLI's `look` prints a person's Wants, Camp and Plan as raw `SheetEntryDto { ... }` records
Follow-up: `LiveView` reads `Mind.LastDecision`, still not saved, so the dev live view says "undecided" after a load until the agent next decides
Revised: #1148 merged first with the two gift lines and their test → kept its wording and test; this PR removes only the catch-alls and turns the build check on
