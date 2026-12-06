Last modified: 2026-12-06

# Opinion replaces familiarity: every agent holds it, from -1 to 1

What one agent thinks of another is one number, **opinion**, from -1 to 1, held by every agent of any
other agent of any species, people and animals alike, each side its own (`Opinion`,
`rebuild/Sim/Minds/Opinion.cs`). It replaces familiarity, which was 0 to 1, kept only by wolves and
hyenas about their own kind, and copied separately for people. The glossary had listed "opinion" as a
word to avoid for familiarity; that is reversed, and "familiarity" is now the word avoided. Only the
learned part is stored; the start (a little above zero for one's own species, zero otherwise) is
computed. Who counts as company is a line per species (`companyLine` in `species.json`, replacing the
Open/Closed group flag): herding species' line sits under a stranger of their own kind's start, so any
of their kind is company at once, and wolves', hyenas' and people's above it. Time together raises
opinion only from zero up, so a grudge is not worn away by standing beside its cause; fading apart
moves it back toward the start. The alternatives were keeping familiarity and adding a separate
relationship value for people (two systems for one idea), and a ledger of typed memories as the truth
(the old game's, bug-prone, and a number is enough for every reader). Decided by Jack on #704
(2026-12-04/05); built in #756.
