# Cleanup: steps between tiles read MapGen.Manhattan and MapGen.Chebyshev

Hypothesis: `MapGen.Manhattan` and `MapGen.Chebyshev` are the Sim's one read of how many steps apart two tiles
are, called about 35 times, but five places write the arithmetic out again: `Company.CompanyAt`'s
within-one check, `Tracks`' two neighbour checks, `SmallGameReport`'s line ordering and one
`NpcSmallGameTests` bound. Each is the same integer arithmetic as the helper, so swapping in the call
changes nothing; the world fingerprint proves it.

Follow-up: `Web/Host/Scenarios.cs` (three) and `Web/Host.Tests/GameHostTests.cs` (six) hold more copies; both
were busy files this run, so they are left for a later pass.
