# Discovered finds show their own names (#1053)

Hypothesis: TileSheet.cs collapsed every discovered StockPool into one "Something you discovered" line; one line per pool with its Name fixes it.
Test: two StockPools on one tile, discovered; sheet must list both names. Failed before the change, passes after.
