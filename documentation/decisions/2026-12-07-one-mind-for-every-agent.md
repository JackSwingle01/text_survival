Last modified: 2026-12-07

# One mind for every agent

A person and an animal are the same kind of thing to the Sim. Every agent the Sim decides for has one
mind type, perceives into one `Memory`, ranks its goals on one ladder, plans through one planner, runs its
plan through one runner, walks routes one way, flees and keeps with its company one way, and acts by
choosing from `Verbs.At`. What differs is what its body can do (diet, gut, hands, speed, senses), its
species' temperament and social structure, the goals its body gives it, and whether a person or the Sim
chooses. No rule asks what kind of mind an agent has; it reads the property that makes the difference.

Before this, the person mind (`Npc.cs`) and the animal mind (`Fauna/`) shared only the layer underneath
them, and kept two copies of everything above it: plan records, route walking, planning again, flee,
following, perception and acting. The copies drifted. People committed to steps and planned again only
on news, while animals planned again on a two-hour timer. Each improvement reached one kind of agent and
not the other. A ticket that moved animals onto the shared records "with no change in behaviour" (#808,
PR #836) shared the records and nothing else, because sharing the rules changes behaviour by design.

Read at full strength. "Shared" means one copy of the code, not two copies that follow the same idea. A
change that brings one kind of agent onto another's rules changes behaviour, and is judged on the benches
against the experience it is for, not on an identical fingerprint. Decided with Jack, 2026-12-07 (spec
2026-12-07 one-mind-for-every-agent). It supersedes "the NPC" in 2026-11-21-every-agent-uses-the-sims-public-interface
with "every agent", and turns 2026-11-22-animals-read-the-slow-world-true's knowledge view into that one interface, with the
animals' version as its simpler implementation.
Where agents really differ in detail, as an animal's memory is simpler than a person's, the difference
lives behind one interface: every mind reads and writes through it, the simpler version is a different
implementation, and contract tests run on every implementation. A difference never lives in a branch of
a rule.
