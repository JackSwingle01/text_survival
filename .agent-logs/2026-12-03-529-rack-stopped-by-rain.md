# #529: A rack stopped by rain or snow says so

Hypothesis:
- Changes: Sim/Stations.cs (TransformationStopped, TransformationStop, Stations.Minute), Sim/Narration.cs, Web/Host/Words.cs
- Affects: the fire-out stop (loses its FireId, which nothing read), the journal's saved events
- Stays green: StationTests, RackTests, SaveFixtureTests, Host.Tests, the fast suite
- First red: RackTests wet-weather stop fails on no TransformationStopped from a rack

Revised: a stop located by tile needs no FireId, and a fire's stop already has its tile → dropped Fire from the event rather than making it nullable.
Revised: the sample save holds no TransformationStopped and the enum is written by name → the fixture is unchanged; the format hash moves by itself.
Revised: FixedWeather cannot change mid-run and a cover change does not alter the sky at the previous minute → the test finds a seed whose sky turns wet while meat dries.
