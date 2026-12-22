# Design goals as tests, run nightly

Hypothesis:
- Changes: `DesignGoalTests` and `PassRusher` (new), a `design-goals` job in `nightly.yml`, `publish_baselines.sh`, `AGENTS.md`
- Affects: the nightly run and the `baselines` branch; nothing a PR's CI runs
- Stays green: every existing test; the goals are `ReportFact`s, skipped unless `DESIGN_GOALS=1`
- First red: all three goals, on main as it is
Revised: a rusher that knew the whole map answered whether the route is walkable, not whether a player who rushes gets away with it → it knows only the ground it has seen, by the game's own sight and memory, and the closed edges it has stood beside
Follow-up: the job is proven only by the first nightly run on main after the merge
