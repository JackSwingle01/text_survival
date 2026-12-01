# #488: Ratchet: comments — Exposure.cs, Fire.cs

Hypothesis:
- Changes: comments only in `rebuild/Sim/Exposure.cs` (43 comment lines of 185 non-blank, 23%) and
  `rebuild/Sim/Fire.cs` (98 of 838, 12%); their two entries in `CommentHygieneTests.OverCommentLimit`.
  Exposure needs about 28 comment lines gone, Fire about 16.
- Affects: no behaviour. Renames, if any, are private or local; public names are read across the Sim, Web and tests.
- Stays green: the fast suite with no test changed but the list; `CommentHygieneTests`.
- Check: `CommentHygieneTests` and a Release build after each file; the fast suite before the PR.

Revised: no scout or adversarial design review sub-agents: the change deletes and shortens comments in two files
and touches no code path; the ratchet test and the fast suite are the whole risk, and the code review at the
end challenges which whys were kept.
Revised: no new test (tdd skipped): the ratchet test is the red (it fails once a file is under the limit and still
listed) and green.
Revised: Exposure's "sun is felt more in the cold" became a named local (`feltMoreInTheCold`) instead of a comment;
every other change is a comment deleted or shortened. Exposure 23% → 9.4% (15 of 159), Fire 12% → 9.4% (77 of 819).
Revised: dropped whys the code already shows (ShelterStep's "never cools a warm day" is `Math.Max(0, ...)`; StartOdds'
5-95% clamp is its MinPct/MaxPct) and field-by-field record docs; kept the reasons (sorted masses, the hottest
flame as catch temperature, the ulp in Weighted, band-by-band billing, the deferred Firecraft pay).
Checked: `CommentHygieneTests` and `ArchitectureTests` pass (22); fast suite 2647 passed, 2 skipped; the ratchet's
remaining command prints neither file.

Review (mp:code-review, two axes): Spec found nothing blocking. Standards found a dangling "asks the same" on
DryRoofLevel, the local wanting a `Factor` name, FuelProps' "would" lost, FireForecast's "also" leaning on a
deleted case, and Warmth's torch/pit notes lost.
Revised: fixed all five (`coldSunFactor`; Fire now 9.7%, 80 of 822). Kept out the `Exposure.At` "nothing else
combines the sky with the tile" and `SiteAirF` "one place" pointers: Exposure sits at its limit (15 of 159), and
`ArchitectureTests` still enforces that rule, so the pointer is all that is lost.
Checked: CommentHygiene, Fire and Exposure tests pass (234).
