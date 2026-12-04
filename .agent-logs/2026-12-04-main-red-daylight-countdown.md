# Main red: the daylight countdown test and the companion's fire (#712)

Hypothesis (handed over, unverified): since #708 the companion keeps the player's camp, so it lights a fire
on the player's tile. Firelight lets work go on after dark, so `Work.TooDarkToWork` no longer agrees with
`Clock.DaylightLeftMinutes == 0` there, and
`GameHostTests.The_daylight_countdown_runs_out_when_work_goes_dark` fails at 21:00.

Checked: reproduced on `origin/main` (22b41c1). Printing each half hour of the walk showed the companion's
pit burning on the player's tile from 20:30 the first evening to 07:00, and the assertion false at exactly
the samples where the sky was dark and a flame was on the tile. The hypothesis holds.

Where the defect is: the test. `DaylightLeftMinutes` is `Weather.MinutesUntilDark`, the sky's forecast, and
`ClockDto`'s doc says it counts down to the dark. `The_nightfire_scenario_opens_dark_beside_a_fire_that_lights_the_work`
already pins that it reads 0 beside a fire that lights the work. `Work.TooDarkToWork` reads
`Weather.LightLevel`, the sky plus any flame on the tile. The two agree only where no fire burns, and the test
relied on the start camp having none. The countdown is left alone.

Fix: the test walks its two days with the player alone (the NPCs are removed after `NewGame`), and asserts
each sample that no flame is on the tile, so a later change that lights the camp another way fails on its
precondition and says so. The assertion on the countdown is unchanged.

Considered and not taken: comparing the countdown with `Weather.IsDarkOut` (it would no longer ask
`Work`, which is what the test's name says); skipping the samples where a flame burns (the walk could come
to check nothing at night).

Follow-up: in the failing walk the companion lit the camp the first night and not the second (the pit was
cold from 07:15 on and the second night was dark). Not looked into: it may be its fuel or its plan, and
nothing here says it is wrong.
