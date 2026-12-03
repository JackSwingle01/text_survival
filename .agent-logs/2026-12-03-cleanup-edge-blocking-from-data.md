# Cleanup: whether an edge blocks is read from terrain.json

Hypothesis:
- Changes: `terrain.json` gives each edge type `blocking`, read as `EdgeRow.Blocking` through
  `TerrainProps.IsBlocking`, but nothing called `IsBlocking`: `Map.Blocked` and the map view
  (`MapView`) each listed Ravine and Cliff by name, a second copy of the rule ("Single source of
  truth"). Both now ask `IsBlocking()`; `Map.Blocked` still picks its words per edge, and throws
  for a blocking edge it has no words for rather than letting it pass.
- Affects: no behaviour while the data says only Ravine and Cliff block (it does).
- Check: build, the world fingerprint and the page proof (cleanup_proof.py), the fast suite and Host.Tests.

Follow-up: `Content.cs`'s header still says edges are carried for climbing cost "not built yet",
though `Trip.Terms` and `Traversal.EdgeMinutes` read their minutes. Not touched: `Content.cs` is claimed.
