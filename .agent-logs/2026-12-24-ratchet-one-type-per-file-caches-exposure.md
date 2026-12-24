# #1220: Ratchet one-type-per-file: Caches.cs, Exposure.cs

Hypothesis:
- Changes: `Sim/Land/`: `Caches.cs` and `Exposure.cs` split, one counted type a file, each into a folder named for it
- Affects: no behaviour
- Stays green: OneTypePerFileTests, fingerprint against origin/main, fast suite
- First red: OneTypePerFileTests fails on the two files once their entries are off the list
