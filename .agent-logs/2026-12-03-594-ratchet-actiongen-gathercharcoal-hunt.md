# #594 Ratchet not-in-actiongen: GatherCharcoal, Hunt

Hypothesis: both activities act once when they start (Fire's Tended Begin, and Fauna's Hunt Begin, which
opens an encounter and lasts one minute for the player), so they need a new Act each, resolved in
`ActionGen.Resolve`, and stay out of `Splittable`. GatherCharcoal needs nothing to choose. Hunt picks a herd
on the player's tile, falling back to the player as prey, which is refused. After a hunt, the later intents
already become Fight rounds. The new Acts go at the end of the enum, so the pinned regression scripts keep
their meaning.

Revised: I ran the scout, the design review and the code review myself, not as sub-agents. The change is
two cases in a test generator, and the ratchet's job text gives the design.

Revised: a probe (150 random scripts of 20 to 40 intents, run straight) found GatherCharcoal collected in a
few scripts, but Hunt refused in all 97 tries: no herd ever shared the player's tile, so the law saw only the
refusal. I added `Setup.Herd`, which spawns one caribou at camp after the NPC and before the fight's wolf.
It defaults to false, so the regression literals compile and run as before, and the minimiser tries
dropping it. After that change the same probe saw hunts start (prey `agent10001` at camp, and wild herds
met on the way). The issue does not name this change. I made it because "so the action-sequence law
drives it" means hunts must actually start.

Checks: `ActionSequence|WhereThingsGo` passed 18/18, the slow long-script law included (run by name
because it is what this change feeds). The fast suite passed 2792 with 2 skipped. The ratchet's remaining
command prints PackTent, TakeOff, Wear.
