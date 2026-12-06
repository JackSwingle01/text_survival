Last modified: 2026-12-06

# Forage in two screens (#774)

Hypothesis: the forage drawer is one render (`renderForage`, rebuild/Web/App/wwwroot/main.js) that
shows the buttons, the bar, the finds, the ground, the clues, the focus and the length at once, and
after a search keeps the last finds (`d.done`) under the choice until the next search. Splitting it
needs only page state: the drawer shows the search screen while a search runs or `d.done` holds its
end, and the choose screen otherwise; a Done button clears `d.done` and `d.logFrom`. No Sim or host
change. The steady run (`shots.mjs --steady`, SCENES) presses Search then Keep walking in one drawer,
so it gains a Done step between them; any new button needs a step there.

- Choose screen: Look for (focus chips and hint), How long, Search and Keep walking. Nothing else.
- Search screen: Stop while it runs; the bar, mood and pack; the finds, what was left, what you were
  told; the clues (a clue that names a focus sets it and goes back to choose); the ground's word and
  effort; the search speed line; Done once it has ended.
- Keep walking is a search too (it turns up clues), so its end shows on the search screen with Done.
- shots.mjs: `forage-open` (choose), `forage-running` (mid-search), `forage-done` (results),
  `forage-after` (choose after Done).

Revised: scout and design review done inline, not by sub-agents: the change is one render function,
its click handler and two shots.mjs entries, all read in full before designing.
Revised: the ground's word, the effort and the search speed line move to the search screen, since the
issue gives the choose screen nothing but what to look for and how long. The Forage dock button still
says the ground's word before the drawer opens.
Revised (review): on the results G and K do nothing (Esc is Done), since no button there shows them; on the choice they search and walk as before.
Revised: the results' Done takes the place Stop had, with Esc on it, as the job drawer's Done does; Esc
on the results goes back to the choice, and Esc on the choice closes the drawer.

Checked: node suites pass; shots.mjs `forage-open`, `forage-running`, `forage-done`, `forage-after`
on the desktop and phones; `--steady --scene start --viewport 1280x860` passes with the new Done steps.
Follow-up: `--steady --twice` on the start scene reports double presses on every drawer's open and close
(Body, Pack, Journal, Save, Make, Forage), none on Search, Done or Keep walking; the opens and closes are
not this change's. The whole `--steady` over every phone did not finish within 30 minutes here, so only
the desktop viewport ran; the nightly run covers the phones.
Revised (review): a Keep walking's results show a full bar and its clues, not the finds box's "Finds
appear here as you search".
