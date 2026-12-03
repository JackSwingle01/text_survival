# #617: Rebuild the CLI as a text front end over GameHost, sharing one interface with the web page

Hypothesis:
- Changes: rebuild/Cli (rewritten: Program.cs arg loop, a TextFrontEnd over GameHost, a text renderer of ViewDto, Dev commands), Cli.csproj (references Host), Host.csproj (InternalsVisibleTo Cli), Sim World (a dev-only event tap that Journal.File feeds, null in play, never saved), Host.Tests (CLI tests in-process), Fingerprint/commands.txt, Phase2GateTests' CLI script, CLAUDE.md, clean-room-architecture.md.
- Affects: the CLI's whole vocabulary and output format (scripts, fingerprint hashes, the Phase2 CLI determinism test). The page and GameHost behave as now. Sim behaviour unchanged (the tap is null outside --dev).
- Stays green: Host.Tests (GameHostTests), Sim.Tests fast suite, CapacityReadTests' scan of Cli.dll, node suites.
- First red: CliTests.Do_by_label_runs_the_forage_and_prints_its_log fails on no TextFrontEnd type.
Revised: the player is offered no Rest verb (only NPCs are) → `rest N` fails in default mode as a label with no match; under --dev it runs Rest directly and refreshes the host's view; listed in the PR as a page gap.
Revised: Wait offers no durations (10 min, one go) → `wait N` repeats the Wait verb until N minutes have passed, stopping when a go ends other than finished or the run ends; Sleep picks its nearest offered duration.
Revised: the fight's Move carries no cells in its VerbDto (the host takes a To cell) → `do Move X Y` posts the cell.
Revised: nothing in Sim or GameHost exposes the events the player would not hear of → Sim's World gets an internal `Tap` list like `Intake` (null in play, never saved), fed by Journal.File, which every event of Step, Finish and Advance passes once; Sim and Host grant InternalsVisibleTo Cli. A Sim change the issue did not name; said in the PR.
Revised (review): the fight's "Wait" and the tile's "Wait" share a label, and so would two enemies' "Face wolf" → during a fight a label matches among the fight's moves first, then all verbs; numbers always work.
Revised (review): an exit from the pacing loop could leave the body's sleep under way, and the next `do` or `save` would throw → every command that starts a job runs one loop that advances while any job is unfinished, the body's sleep included.
Revised (review): a view's log is the host's last 40 lines, so a chunk that adds more loses the overlap → the CLI prints a "(earlier lines not shown)" marker when no overlap is found.
Revised (review): a label absent on a seed fails the script, while a refused verb is a game answer → refused verbs print their refusal and the script goes on; commands.txt is checked on all four seeds.
Revised (review): the boundary check would miss bare `Step(` and comments could false-match → the test strips comments, scans every Cli source but Dev.cs for `Sim.`, `Verbs.`, `World`, and `new <Activity subclass>(` with the subclasses found by reflection.
Revised: a label one seed offers and another lacks (Eat berries, Drink, Add sticks) fails the fingerprint script, and would fail it on main after any change that moves a find or a fire's roll → `try COMMAND` runs a command and, when it names nothing on offer (ArgumentException), notes it and goes on; a bare bad command still fails the script.
Revised: Phase2GateTests' CLI script changed to the verbs' labels: `rest 120` is `wait 120` (no Rest verb for the player), `fuel birchbranch 3` is `try do Add birch branches` (a verb adds 1 kg, and seed 17's fire does not catch), the careful walks are `try` (offered only where pace matters).
