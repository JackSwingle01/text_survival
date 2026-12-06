Last modified: 2026-12-06

# Plans commit to steps

An agent commits to its plan's steps and plans again only on news: a step failing (refused, nothing
there, no way there, out of time), an interrupt (a stat worse than the goal, a Critical core, a predator in
reach), a time limit, or the goal met. A step is chosen once, when the plan is made, and is never chosen
again because the agent took a step and now stands somewhere else; walking to it runs only the quick
checks. Before, an NPC decided again after every activity, and a walk is one activity per tile, so every
tile re-derived the target from where it stood and one step could flip the answer (PR 797's bench: 3116
reversals in 20 seeds of 60 days, against 2046 on main; fire sites moving with the NPC, flees toward a
predator, water and food plans flipping between two tiles). Left out on purpose: planning again because
something better turned up on the way. What the agent sees still goes into memory and counts in the next
plan; reacting to it mid-plan is the flipping this ends. A failed source is marked and passed over for a
day, so the plan made next does not choose it and fail the same way. Decided with Jack (spec 2026-12-06
plans-and-steps, #807).
