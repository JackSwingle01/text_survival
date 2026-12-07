# #852: Route maps without per-search dictionary copies

Hypothesis:
- Changes: Trip.Routes' copy out of the scratch, RouteMap's storage (three arrays in settle order), RouteScratch gains each settled tile's position.
- Affects: nothing a player or agent sees; every route search allocates less (measured on #851's branch: identical saves on four seeds, allocation down 3–5%).
- Stays green: TripTests, PlannerTests, NpcPlanTests, TravellingTests, the fast suite; the world fingerprint against origin/main.
- First red: none expected; a lookup bug shows as a route or minutes mismatch in TripTests or a fingerprint difference.
