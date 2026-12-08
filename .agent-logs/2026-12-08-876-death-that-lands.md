# #876: Death that lands: hold, fade to a last heartbeat, wash in the cause's colour

Hypothesis:
- Changes: new `death.js` (washOf, the DEATH step table, deathAt, beatsIn, the wash's paint), `sound.js` (a world gain under the muffle, fadeWorld), `body-sound.js` (beat takes a gain), `map.js` (hold the camera, paint the wash while dying), `main.js` (S.dying from the first died view; the veil blocks input empty until the facts step, then the end screen), `style.css` (an empty veil while dying), `shots.mjs` (the dead shot waits for the facts), a node test `death.test.mjs`.
- Affects: today a died view shows the end plate at once, the ambience cuts to silence (ambience.update(null)) and the body sound goes to SILENCE; the map keeps easing the camera. The view's death cause is one of "The cold", "Thirst", "Starvation", "Blood loss", "Wounds" (an attacker, or unnamed injuries), or an accident or work slip capitalised ("A stumble", "A fall on sharp rock", "A slip on ice", "A fall on rock", "A hard fall", "A wrench", "A slip at work", "A fight").
- Stays green: the web node suites (`node --test rebuild/Web/tools/*.test.mjs`), shots `--shot dead`.
- First red: death.test.mjs fails on the missing module.

Revised (review): the dead scenario sets S.view without apply() → the dying clock starts in renderEnd, the first time it sees a died view.
Revised (review): matching on the cause's display text has a silent catch-all → kept text matching (a cause kind across the boundary is more than the ticket asks), and the node test lists all 13 causes the Host can send, read from the Sim's sources.
Revised (review): SILENCE to the body sound opens the muffle and cuts the breath → while dying the last hearing is held, its breath faded with the world, the muffle kept.
Revised (review): a death mid-walk keeps moving drawPos → the map holds the walker where it stood at death and stops the walk's bob.
Revised (review): the map's red pulse kept beating at the dead body's rate → while dying the map's pulse beats only on DEATH's beats, and the map hands those beats to the body sound.
Revised (review): a hidden tab would play every beat at once on return → beats older than a frame's clamp are dropped.
Revised (review): clicks through the hold could land on New game → the end plate's buttons wake after SURE_MS, as the new-game confirm's do.
Revised (review): fadeWorld(1) must precede a new run's sound → apply() restores the world when the view is not died.
Revised: the ticket names sound.js's master; fading master would mute the last heartbeat on the body bus → a world gain between the muffle and master fades, the body bus stays on master.
Revised: "the wash appears at once" under reduced motion → the wash snaps in full at its step's start; the sound fades as usual.
Revised: freezing the camera outright left the dead scenario's map off screen (the camera was still aimed at the seed's first view) → the death's first frame takes the camera's aim as any frame does, then the aim is held and the camera only finishes its ease.
Revised: under the end plate's 80% veil the wash hardly showed → a death's facts sit on a lighter veil (.veil.washed, 35%).
Revised: shots needs the other washes to judge the colours, and the Host has only the bled-out death → shot states dead-cold and dead-starved swap the cause on the page before the wash comes.
Follow-up: the sound (the world's fade and the last heartbeats) is checked only through the DEATH table's node tests; nobody has listened to it in a browser. A person should play `?scenario=dead` with sound on.
Revised (review): a second render within SURE_MS rebuilt the end plate's buttons awake → whether they are asleep is read from the death's clock on every render, and the page renders again when they wake.
Revised (review): fadeWorld(1) ran every frame, and only on the next frame after a new run (the log's "apply() restores" never held) → followDeath restores the world at once when the death ends; no per-frame call.
Revised (review): numeric names lacked units (from, ms, dying, world, wash) → atMs, forMs, dyingMs, worldPct, washLevel.
Revised (review): washOf's `?? ''` was a stand-in → removed: a died view always carries its cause. Matching on the cause's text stays, as the ticket asks ("read from the view's death cause"); the test that reads the Sim's sources catches a new cause.
Revised (review): the dead walker still twitched and blinked → neither while dying.
Follow-up: the empty veil during the hold does not trap focus, so Tab and Enter can reach controls behind it; the end plate already had this before the change.
