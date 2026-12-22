# Cleanup: old-web.css holds only what the page uses

Hypothesis:
- Changes: rebuild/Web/App/wwwroot/old-web.css
- Affects: no element's style: only rules no element on the game, Tribe or observer page can match, and tokens nothing reads
- Stays green: the page's node suites, shots.mjs on every state, the fast suite
- First red: none; the change deletes unreached rules, so the proof is the cleanup proof and the computed styles compared

Revised: comparing computed styles would need a second harness beside shots.mjs → every removed selector is checked to need a class no page script, page or host file names, and the cleanup proof shoots every state
Follow-up: style.css and band.css, observe.css may hold unmatched rules too; style.css was claimed by open PRs, so it was left alone. A node test that every class in the stylesheets is named by a page script would find them and keep them out
Follow-up: the page proof takes over an hour on the runner, past the one-hour cap on a command the cleanup prompt relies on, and the run's GitHub token expires in that time
