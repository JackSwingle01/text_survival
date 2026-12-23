# #1178: Ratchet one-type-per-file: Fire.cs, Stations.cs

Hypothesis:
- Changes: `Sim/Fire/`: `Fire.cs` and `Stations.cs` split, one counted type a file; `Stations.cs` and its types move into `Sim/Fire/Stations/`
- Affects: no behaviour
- Stays green: OneTypePerFileTests, fingerprint against origin/main, fast suite
- First red: OneTypePerFileTests fails on the two files once their entries are off the list

Revised: `Fire.cs` already sits in a folder named for its type → `FireState.cs` and `BurnForecast.cs` go beside it; only `Stations.cs` gets a new folder
Revised: `FireState.cs` alone is over the comment limit at 18%, and the job is move-only → added it to `.github/comment-share-allowed.txt` rather than cut comments
