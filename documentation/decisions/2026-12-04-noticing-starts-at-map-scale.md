Last modified: 2026-12-04

# Noticing starts at map scale

Noticing is one module, `Noticing` (`rebuild/Sim/Minds/Noticing.cs`), built first at map scale: every
watcher, animal or person, asks it whether it notices an agent or a food source from where it stands,
and nothing else on the map decides that. Its interface works in metres (100 m a tile) and answers yes
or no, so any randomness it ever needs lives inside it; today within reach is certain. The inputs that
already existed extend to every agent rather than being rebuilt: attention (`PreyNotices`' multipliers
for fleeing, lying up and off hours) scales every watcher's reach, a species' stealth shortens every
watcher's sight of it, people included, and a person's nose (0.3) counts. Combat's detection
(`Combat.DetectionChance`, the sighting pools, `DetectionFactor`), `Fauna.PreyNotices` and
`Fauna.SawItComing` join at the combat rebuild (#59), which brings the posture and gait term that closes
the gap between the map's reach (a walker seen 1.1 km off, for certain) and a fight's (almost no chance
past 100 m); the module is not fitted to today's combat. Senses and effects not yet built (hearing,
darkness) get no placeholder entry or factor of 1: each comes with its feature, as one change in the
module that reaches every agent. Decided with Jack on #384 (2026-12-04).
