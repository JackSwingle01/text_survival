# Cleanup: "Where things go" stops pointing at the 2026-11-21 audit

Hypothesis: the rule "where a kind has two homes" in `documentation/clean-room-architecture.md` says the
merges are listed in `documentation/rebuild/2026-11-21-architecture-audit.md`. That audit describes files that
are gone (`Tags.cs`, `Access.cs`, `Knowledge.cs`, `Carrion.cs`, `Renewal.cs`), so it is not the list of open
merges. The table's "Today also" notes are. The Effect row's "carcass spoilage is `Carcass.cs`'s own scale (to
be merged into one kernel, see the audit)" is done: `Carcasses.Step` grows a carcass's Spoiling and Frozen
through `ItemEffects.Next` by raw meat's rule. The section also still names a `dev/` folder, which #653
removed. Fix: point the rule at the "Today also" notes, say how carcass spoilage works now, drop `dev/`.
Docs only, so the proof's class is docs.

Survey also found, not taken:
- `Fighter.BoldnessModifier` and `SignalModifier` (`Combat.cs`) hold additive values, so by the naming table
  they are Deltas (content already calls the seed `BoldnessDelta`). They are saved fields, so a rename changes
  the save format.
- `WorkSession.DoneKg` (`Work.cs`) is saved and never read or written outside its declaration.
- `Narration.Pct` repeats `Names.Pct`; `Cli/ViewText.Pct` is a third copy.
- `SpeciesNamedInCode` (`WhereThingsGoTests`) is a ratchet with debt and no section in
  `documentation/ratchets.md`; burning it down needs design work (#379, #381, #389).
- `documentation/verification.md` names `BleedMlPerHour`, which the code calls `Bleeding.MlPerHour`.
