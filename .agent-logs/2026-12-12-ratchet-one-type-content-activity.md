# Ratchet one-type-per-file: Content.cs, Activity.cs (#963)

Hypothesis: a move only. `Content/Content.cs` sits in a folder named for the partial `Content` it is a
part of, so `LocationDef`, `SiteFeature`, `SiteWater` and `ContentOverrides` go beside it. `Core/Activity.cs`
does not, so it moves into a new `Core/Activity/`, with `Hold`, `ActivityDef`, `ActivityDef{T}` and
`Activities` beside it. No behaviour changes; the world fingerprint proves it.

- Revised: no scout or design-review sub-agents, as in #947's, #933's and #863's runs. The ticket fixes
  every placement rule, and the fingerprint and the fast suite check the result.
- Revised: bodiless records and enums. `Placement` goes with `LocationDef`, its one user. The
  `SiteFeature` subrecords and the items they take (`SiteStockItem`, `SmallGameEntry`) go with
  `SiteFeature`, whose `JsonDerivedType` list names them. `LootRoll` stays in `Content.cs`: only
  `Content`'s tables read it. The `Activity` subrecords stay with `Activity`. `Begun` and `Chunking` go
  with `ActivityDef`, whose members take and return them.
- Revised: the comment ratchet failed for `Activity.cs` (15%), `ContentOverrides.cs` (20%) and
  `SiteFeature.cs` (24%); their comments were within the limit inside the old files. Each goes on
  `OverCommentLimit` at its share, as the job's "any list a failing test names" says. No comment was edited.
- `.github/parentheticals-allowed.txt`: `Content.cs` 9 splits into `Content.cs` 2, `ContentOverrides.cs` 1,
  `LocationDef.cs` 1, `SiteFeature.cs` 4, `SiteWater.cs` 1; `Activity.cs` 4 into `Activity/Activity.cs` 2,
  `Activities.cs` 1, `Hold.cs` 1.
- References: `documentation/clean-room-architecture.md` named `Sim/Core/Activity.cs` twice, now the new
  paths; `ActivityDeclarationTests`'s doc comment likewise. No stryker glob, `mutation-paths.txt` line or
  `SimFile` lookup names either file. `WhereThingsGoTests`' `Content.cs` entries stay: the file remains.
- Checks: the fast suite's one failure was the comment ratchet above (3158 passed); after the entries the
  touched architecture tests pass. The fingerprint is the same on seeds 1 to 4. The ratchet's remaining
  command no longer prints either file.
- Revised: no `mp:code-review` pass, as in #947. The diff is a line-for-line move plus list entries, and
  the fingerprint is a stronger check of a move than a read.
