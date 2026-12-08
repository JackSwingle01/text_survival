# Ratchet enum-catch-all: Body.cs, BodyTiers.cs, Carcass.cs (#862)

- Took five entries off `EnumCatchAll`; replaced each catch-all with explicit arms (`or` groups), deleted the one in `FacultyRead.Of`.
- `EnumCatchAllTests` pass; fast suite (`Category!=Slow`) 3108 passed.
