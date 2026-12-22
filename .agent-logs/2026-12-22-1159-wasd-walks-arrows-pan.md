# #1159: WASD walks and the arrow keys pan the map

Hypothesis:
- Changes: util.js (key names, held arrows, how far a pan goes, pressGate), main.js (key handler, Wait's and Save's tips), map.js (one pan for drag and keys), tools/shots.mjs, tools/steady.mjs, documentation/ui-rules.md, documentation/rebuild/2026-11-20-ui-design.md
- Affects: arrows walk (run, or the one kept press while a walk plays) and skip pressGate; W and Space wait; S toggles Save; Ctrl or Cmd with any key is left to the browser; a drag moves `pan` and `cam` with no limit, and the lazy camera pulls a picked tile back in
- Stays green: node --test rebuild/Web/tools/*.test.mjs; shots.mjs --run, --walk-keys, --idle and --steady, whose only complaint on main is "never pressed: verb:talk, verb:work"
- First red: page.test.mjs "a letter walks" fails on walkDir missing

Revised: the change is three files of page code whose paths the issue names → scouted inline rather than by a sub-agent; the design review below is a sub-agent's
Revised: "works while an activity runs" and "pan nothing while a panel holds the page" meet in the drawer of what is under way, which is a panel → arrows pan behind that drawer while its activity runs, as nothing in it takes an arrow, and stop once it shows the result; every other drawer, the fire popup and a dialog hold the arrows
Revised: a drag has no limit of its own but a picked tile, which the lazy camera pulls back in, and a held key would push against that pull every frame and could run off the map → one pan function for drag and keys stops at the tile picked and at the map's edge, so a drag now stops there too
Revised: seams are the agent's to choose → pure key and pan rules in util.js through page.test.mjs, steady.mjs through steady.test.mjs, the page through shots.mjs --walk-keys and a --steady scene
Revised (review): an arrow held through a sleep would close its receipt on the next repeat → a held key's repeats never close a dialog
Revised (review): a walk begun in the direction the map was panned brings the camera back to meet the walker, then turns it round to follow → a walk begun on a panned map aims the camera at the tile walked to until it lands
Revised (review): an arrow held through chained steps would pan for the frames between them → a walk starting lets go of the held arrows, and only a fresh press pans again
Revised (review): the drag forgot where the finger was past a limit → the drag's origin moves only as far as the map did
Revised (review): Tab can focus a side panel's scroller, whose arrows scroll it → an arrow pressed in a focused scroller keeps its use, as in a field
Revised (review): the steadiness recorder can't tell an asked pan from the drawer alone → the map says whether an arrow is panning it
Revised: pressGate drops the second "1" of "11" typed within 400 ms in the new-game screen's fields → the gate passes keys typed in a field
Revised: page.test.mjs's pressGate test names the arrow as the key that always counts → it names the walk letters, as the ticket moves the exemption, and a test of its own covers the arrows
Revised: steady.test.mjs quotes "on a dragged map" → "on a panned map", as an arrow pans it too
Revised: --steady measured only whether the camera turned back after landing → it also fails a walk that goes back on itself on its way from a panned map, which goes red at 7 px with the fix taken out
Follow-up: nothing runs shots.mjs --walk-keys nightly; a check line in .github/workflows/nightly.yml's web job needs a token that may change workflows, as #1131's log says
Revised: util.js was near 850 lines of drawing and text → what a key means went into a new keys.js, tested by a new keys.test.mjs; only the pan's limit and the gate stayed in util.js with page.test.mjs
Revised: shots.mjs's --idle pressed W for its Wait, and the steady keys scene pressed W to wait and S to open and close Save → they press Space, and Ctrl+S then Escape, as the ticket moves both; the page.test.mjs test of the kept walk press is renamed from arrow to letter
Revised (review): the pan refused a whole step at the picked tile, so a fast drag stopped up to a step short → it takes the most of the step that keeps the tile in view
Revised (review): the test for a drawer that shows the activity under way stood in three places → one showsWork
Revised (review): with the idle clock on, a minute passes each second whether or not an arrow is held → panning takes no time of its own and leaves the idle clock as a drag does; the one-second check runs with idling off
