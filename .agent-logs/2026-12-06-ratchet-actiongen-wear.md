# Ratchet not-in-actiongen: Wear (#816)

- Added `Act.Wear` to ActionGen: picks among carried gear kinds with a slot; empty pack gear is refused like TakeOff.
- Not splittable (one-minute verb). Removed `Wear` from `NotInActionGenYet`.
- ActionSequence and WhereThingsGo tests green; fast suite 3015 passed.
