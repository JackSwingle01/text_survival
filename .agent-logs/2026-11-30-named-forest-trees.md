# Named sites on Forest can be felled

Ask (Jack, on #419): a forest said "there are no trees here" to the hung cache. Named forest sites should allow felling.

Hypothesis: a named site's pools replace its terrain's (`Pools.Drawn` returns early), and 17 of the 25 sites dealt onto
Forest list no `trees` feature, so they have no `TreePool`: no Chop, `mem.Trees` false, the hung cache refused. Fix in
`Pools.Drawn`: a Named site with no tree pool of its own gets its terrain's (`terrain.json`), the same unlimited stand
plain Forest has. Sites with their own trees (Birch Stand, Old Oak...) keep only theirs.

Revised: first put the forest pool before the site's discoveries, mirroring open land's order → moved last, because a
save holds pool state by index, and a pool put in front of the discoveries would shift the ones a save already holds
state for at those sites.
Revised: the comment explaining it pushed `Pools.cs` over its comment ratchet (11%) → folded into the existing two-line
comment above the site branch.
Follow-up: Krummholz Zone ("barely knee-high") on Forest now has Forest Trees at 100 minutes to fell. Give it its own
small stand if that reads wrong.
