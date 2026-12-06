# #770: Walking and actions answer at once: a smooth walker, and redraws of only what changed

Hypothesis:
- Changes: rebuild/Web/App/wwwroot/main.js (run, playClock, placeWalker, render), util.js (setHtml reports a change), style.css (a pressed verb), tools/shots.mjs (walk-mid, walk-smooth, fuel-steady checks)
- Affects: a walk's chunks (the first is sized as if the walk took 60 minutes, since the host gives no total before the crossing starts: one 4-minute chunk of a 5-minute walk, the 80% jump); the walker set to a chunk's end at once and left there on the last chunk; a chunk's view shown only after its paced minutes play (fuel shows 1.1 s after the press); every render re-fits the dock labels (forced layout) though the dock is unchanged; render twice at an action's end
- Stays green: web node suites, shots.mjs --run --replay, the existing shots states
- First red: shots.mjs walk-mid fails on "the walker never showed between the tiles" (0.00 … 0.80 … 1.00); fuel-steady fails on "the fire showed the fuel 1151 ms after the press; the fuel button never showed the press"
Revised: on main the fire popup keeps its box through a fuel press (desktop and four phone layouts), and the desktop Here drawer moves 5 px only when its rows change (a fuel's label) → no layout fix to make; fuel-steady keeps the box check as a guard, and the lag Jack saw is the 1.1 s before anything shows
Revised (review): prefetching the next chunk while one plays changes stop (one more chunk) and sizes a host-handed sleep's first chunk at the old rate → dropped; AOT costs 25–40 ms a game minute against a 500–1200 ms walk pace
Revised (review): a stopped walk ends with no chunk played, and a walk that ends in sleep hands over a non-walk job → the walker goes to the view's place whenever the job under way is not an unfinished walk, and to the place on every job's end
Revised (review): clearing busy before the autosave lets saveMeta read a later view → the meta is read before client.save is posted
Revised (review): re-fitting dock labels only when the dock's HTML changes misses a dock that changes width with unchanged HTML → a ResizeObserver on the dock replaces the window resize listener
Revised (review): fuel lands on the first advance, two worker calls after the press (130 ms+ each in the interpreted build) → fuel-steady asks for it within half the 1 s pace, not 250 ms
Revised: a job's finally cleared busy whenever it was set, and with busy cleared before the autosave the next press had set it again → the next job's busy was cleared mid-job and a second press posted a verb over it (phone receipt state, 'A job is under way') → a local flag says whether this job has ended
Revised: with each chunk applied at once but no prefetch, the walker hopped 0.2 of a tile chunk to chunk (each advance outlasts its paced 130 ms in the interpreted build, so the glide got no time) → a walk asks for its next chunk while the current one glides, and a walk's chunk glides for its whole paced time; only walks prefetch, and a stop waits for the chunk in flight (walks offer no stop today)
Revised: fuel-steady's 500 ms limit flaked under load (two worker calls took 569 ms in the interpreted build) → it asks that the fuel show while the clock is still playing its minute, which holds however slow the worker is short of outrunning the pace
Revised (review): the fire's feed animation still ran in finishJob, after the paced minute → it plays as the fuel's chunk lands
Revised (review): an error mid-walk left the prefetched chunk running unseen, so the page fell behind the world → the job's error path awaits it and shows its view
Revised (review): a host-handed job (dropped asleep) kept the chosen verb's button marked → the mark clears when the job changes
Revised (review): an action still ends with two renders (the last chunk's, then busy clearing in finishJob), down from three; the second is needed since busy changes what the page offers → kept
Follow-up: the desktop Here drawer is a centred modal, so when a fuel row's label changes it grows or shrinks about both ends (5 px each); whether drawers should hold their top edge is Jack's call
