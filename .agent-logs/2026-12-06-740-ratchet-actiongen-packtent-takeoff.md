# #740 Ratchet not-in-actiongen: PackTent, TakeOff

Hypothesis: both activities act once when they start (Shelters' PackTent Begin takes the tent off the tile
and stops "packed" on its first minute; Work's TakeOff is a Whole-chunked Worked activity), so each gets a
new Act at the end of the enum, resolved in `ActionGen.Resolve`, and stays out of `Splittable`. PackTent
needs nothing to choose; it is refused unless a tent is pitched here, which the kit's `hide_tent` and the
`tent` camp recipe (reached by Act.Build) make possible. TakeOff picks among the kinds the player wears
(everyone starts dressed), falling back to a kind for a refusal. Wear stays on the list: not this batch.

Revised: I ran the scout, the design review and the code review myself, not as sub-agents, as #594's run
did. The change is two cases in a test generator, and the ratchet's job text gives the design.

Revised: a probe (150 random scripts of 20 to 40 intents, run straight) saw TakeOff take a garment off 77
times, but PackTent refused in all 52 tries: "there's no tent to pack up here". Camp has its own shelter
(an overhang on some seeds), so Build can't pitch the kit's tent there, and no script reached a bare tile
with the tent and the tent recipe. As #594 added `Setup.Herd`, I added `Setup.Tent`, which takes the
camp's shelter away and pitches a hide tent there. It defaults to false, so the regression literals
compile and run as before; the generator sets it one time in four, so most scripts keep the camp's own
shelter; the minimiser tries dropping it. After that, the same probe saw 13 tents packed. The issue does
not name this change; "so the action-sequence law drives it" needs packs that happen.

Checks: `ActionSequence|WhereThingsGo` passed 18/18, the slow long-script law included (run by name, as
it is what this change feeds). The fast suite (`Category!=Slow`) passed 2982 with 2 skipped. The
ratchet's remaining command prints only Wear.

Follow-up: Wear is the last item; its batch deletes `NotInActionGenYet` (ratchets.md "When empty").
Revised (review): I read the diff myself; it found nothing to change, so there is no review commit.
