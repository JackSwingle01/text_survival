# Cleanup: delete rebuild/Web.Spike

Hypothesis:
- Changes: rebuild/Web.Spike goes; its REPORT.md and screenshot move to documentation/wasm-hosting-spike-2026-11-21.*; the five places that cite the report point at its new home
- Affects: nothing observable; the spike is in no solution and nothing builds it, its README said to delete it once the hosting decision was made, and rebuild/Web is built on that decision
- Stays green: the fast suite; the world fingerprint is unchanged
- First red: none, a behaviour-free deletion

Revised: the report's `Host/GameHost.cs` and `tools/` paths name the spike's deleted files → its header line says the paths were the spike's, instead of rewriting a measured report
