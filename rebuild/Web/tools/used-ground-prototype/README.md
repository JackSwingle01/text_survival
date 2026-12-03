# Used ground textures: PROTOTYPE (issue #612)

Throwaway. It answers one question for the build ticket: how worked, grazed, felled and picked ground
look painted on the map. It lives on this branch only; main keeps the decision, recorded on #612.

- `terrain-core.prototype.js`: a copy of `App/wwwroot/terrain-core.js` with four more cell-state
  numbers (worked, grazed, felled, picked, each 0..1). Search it for "USED GROUND".
- `scenes.js`: the 6 x 4 cell scenes, by terrain and column (alone and in combination), beside a
  bedding ground's trodden earth, a trail and a path.
- `index.html` + `page.js`: the page, with season, amount and zoom.
- `render.mjs`: the same sheet as a PNG, no browser: `node render.mjs winter 1 out.png`.

Run it:

    ./stage.sh /tmp/ug && node ../serve.mjs /tmp/ug 8190    # then open http://localhost:8190

One change to the renderer itself rides along: a bedding ground (trodden) with no route near it is
drawn trodden here; on main the trampling is drawn only in cells within one of a route.
