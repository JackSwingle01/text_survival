# #441: Nightly tests failed (c20c1b6c)

Hypothesis:
- The eight failures share fewer causes than tests: the two cohesion-gate seeds one budget, the two herd seeds one
  behaviour, the property test its own bug, the two quick durations and the wall clock CI timing.
- Check: replay each by its command on main, find the cause before any change, report to Jack before pushing.

Revised: the property test is a real bug, not flakiness. `Shelters.Minute` stopped on "no piece part-worked" while
the refusal asks "no piece of this material part-worked" (`IsWorking`): a stick left part-worked kept tinder work
going after the tinder ran out. Minimised script found by the test itself; probe printed the pack per minute.
Revised: the stuck hyenas are an 11-minute bounce (probe of agent112, seed 42, days 51 to 55): planned Food to the
wolves' kill (`MeatAt`'s `WalkerKeepsOff` covered foxes only), `HeldKill` fled it a tile, the kept plan sent it back.
Revised: widening `WalkerKeepsOff` was not enough for the new unit test: a hyena whose route crossed a held kill
bounced the same way. `Needs` now keeps off only a held kill its plan ends at.
Revised: the budgets are #415's raise not carried to the cohesion gate (406 MB/day base) or to the 120 s backstop.
Jack chose the numbers (thread, 2026-12-03): 26,300/30 a day, 180 s, and the phone drawer at 50%.
Revised: the web job's phone failure never reached the issue: the Checks step's shell has -e, so `timeout ... > log`
failing ended the step before the .check file. Reproduced with a stub `timeout` under `bash -e -o pipefail`.
Checked: both regression tests red on main, green here; herd long-runs 5/17/42 at 0.51/0.90/0.64 days (limit 2)
before the `Needs` change; fast suite 2,727 passed; web node suites 70 passed.
Follow-up: allocation keeps rising (local main 1,160 MB a day on seed 42 vs CI's 877 on Dec 1), likely from work
moved to every minute (#437, #430, #438); worth a profile before the next raise.
Follow-up: the cohesion gate's pack checks flip with any behaviour change (main's seed 123 now dissolves a pack).
Revised: the nightly on the branch went green but for property-search, whose random seeds found two more chunking
bugs of the same kind (a stop the minute checks differently from the step's refusal): a tree chopped until the next
piece won't fit (checked before the chop, so one long step lived a minute more), and butchering on after the hands
gave out (`BodyRefusal` checked only at the step's start). The room is checked after the chop; `Work.Minute` stops
on `BodyRefusal`. Both red before, green after (minimised script; CsCheck_Seed=5hSlt-nczcn4).
Checked: fast suite 2,728 passed.
Follow-up: `Shelters.Minute` and `Making`'s minute check `Crippled.Refusal` only at the start as well; same class.
