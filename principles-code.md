# Text Survival — Code Principles

Decided rules come first: "Where things go" in `documentation/clean-room-architecture.md` and the
records in `documentation/decisions/`. This document is for the judgement calls they leave open: the
tactics of writing code, and whether and how to add something new. What the game should feel like
is in `principles.md`.

---

## Modelling

**Model causes, not outcomes**

Store what things are; derive what they do through general rules that every system reads. The body
is the model: injuries and stores are kept, faculties are read from them, and nothing outside a body
knows why it is slow, so a broken leg, starving and a heavy pack all reach the world the same way.
Conditions, tissue condition and deprivations are derived the same way, never kept in sync by hand.
A state machine is the same: its state is read from what is stored, so its transitions are visible
in one rule.

When an outcome is wrong, fix its cause: a stat, a rule, a missing pressure. A flag or category that
names an outcome (`IsQuarry`, `IsSkittish`, `IsMegafauna`) is the smallest change for one failing
case and the most expensive one overall: every system has to respect it, and it never generalizes. A
new flag or category on an agent or a species says in its PR why it can't be derived.

**Single source of truth**

Each number, rule and read has one place to change it. Before adding something, find the system
that owns the rule and extend that rule, so every case it covers changes with it; a parallel
mechanic, or a case inside the rule, is a second source. Which system owns what is decided in
"Where things go" ("A system owns one set of rules").

**Question artificial distinctions**

Merge concepts until there is a concrete reason to separate them. The player, NPCs and animals are
one agent model, and a herd is derived from the animals on a tile; anything at a place is a location feature, told apart by the verbs it offers.

One agent model means one copy, not two that follow the same idea: one mind, one memory, one set of
verbs, one runner, one way of walking a route (decision 2026-12-07-one-mind-for-every-agent). Agents
differ in their bodies and what they want, never in which code decides for them. Two minds that each
have their own version of a step (a walker, a flee, a sensing clock, an interrupt list) are a bug to
merge, and the merge is allowed to change behaviour.

**Systems first; balance is a separate pass**

System design is decided on realism and how the systems fit together, never on how a run or a bench
comes out. Balance is tuned afterwards, as its own work: the smallest nudge, within a realistic
range, through existing stats and systems. A balance change touches numbers, not rules. If a number
can't fix it, a system is missing, and that is a design question, not balance.

---

## Structure

**Deep modules; pull complexity down**

A module hides a lot behind a small interface, and takes the hard work on itself rather than handing
it to callers. Callers read a body's faculties and never see the tiers beneath them; a fire burns on the
world's minute, so no caller schedules it. Hidden details are details you can change tomorrow.

**Different layer, different abstraction**

Each layer adds meaning to the one below. The body's tiers show it: tissue condition becomes blood
and breath, which become capacities, which become faculties. A layer that only forwards calls
shouldn't exist.

**Data objects don't reference their parents**

Data refers to other data by ID. When processing needs context, the processor receives both objects,
so the dependency graph stays one-way.

**Predictability**

Names and signatures say what a function does. Side effects are visible in the signature.

**Never fail silently**

An invalid state throws; a failed lookup is reported. The content-load test checks every reference
in content resolves, and a refused action returns its reason and what is missing (`Refusal`). A
value that is unknown stays unknown, so a missing input shows up where it is missing.

---

## Practice

**Think through scenarios before building**

Walk concrete scenarios through the design and check it supports them. For a system with many parts,
map the dependencies visually first, as the body's tiers were: what is stored, what is read from it,
and what decides on it.

**Self-documenting**

The default is no comment. Names, types and small functions say what the code does; a comment holds
only a why the code can't show: a linked decision, a source for a number, a unit or physical
reason. History goes in commits and decision records.

Write down only what was decided. A comment, content note or doc states a decision someone made, so
a species note like "it never comes at anyone for food" is written only if someone decided it. A
decision that holds for now, or under a condition, is written with its condition.

Copy no fact into a comment or doc. Members of a set that will grow, a value a constant holds, a name
or number from another file, a measurement: each has one home, and a copy goes stale silently when
that home changes. Name the home, or say nothing. A rules doc states the rule and names where its
cases live; it does not catalogue them. A comment never answers a review point; that goes in the
commit message. Asides in parentheses are where these copies hide, so comments and the evergreen docs
hold none: `./run lint` fails on a new one. Fix one by asking what it was doing for its reader.
Most are copies, and the copy goes. Some carry a signal that deleting would erase: an aside that says
what a name means shows the name is wrong, so rename it; one that justifies or excuses the code marks
a smell, so fix the cause; one that qualifies a sentence shows the sentence was not quite true, so
rewrite it. Never move one behind a colon or a dash: that keeps it as it was.

At the comment limit, which `./run lint` checks on commit, make room by deleting comments that restate the code,
narrate it or record history, and keep every needed why.

---

## Naming

A name says what a value is, how big it can be and how it is used, so the reader never has to
read the code around it to find out. The suffixes serve that; a suffix that leaves the reader guessing
fails it, whatever row it matches.

Numeric names carry their units: `timeMinutes`. A unitless value that a rule combines with another
takes the suffix for how it is combined:

| Suffix | Range | Baseline | Op | Example |
|---|---|---|---|---|
|**Delta**|-inf...inf|0|+|`CaloriesDelta`|
|**Factor**|0...inf|1|*|`WindFactor`|
|**Pct**|0...1|1|*|`CapacityPct`|
|**Level**|0...1|0|1-x|`InsulationLevel`|
|**Chance**|0...1|none|< roll|`BlockChance`|

The stem names the quantity the value is, not the input it was worked out from: the speed a load
costs is not `loadLevel` beside `effectiveLoad`. A subtracted term is a Delta with its sign flipped, or
names its direction: `fatPenalty`. A value that fits no row, such as a ratio fed into a curve, is named
for what it is; never bend it into the nearest suffix.

---

## The test

For a feature or a fix:

1. What cause produces this outcome?
2. Which system owns that rule?
3. Is anything stored that could be read?
4. Is a number changing to fix a rule, or a rule to fix a number?

Each of these in a diff is a smell; take the move, or say in the PR why the thing can't be derived:

- **An outcome flag or category** → store the cause it names, and read the outcome from it.
- **A kind check in a rule** (`species == ...`, `agent is Player`, `Mind is NpcMind`) → read the
  property that makes the kind behave that way.
- **A second copy for another kind of agent** (an animal's walker beside the person's, a person-only
  verb path) → share the one copy, and judge the change on the benches.
- **A threshold, floor or guard added to turn a run or test green** → find the missing pressure;
  balance is a separate pass.
- **A stand-in** (`?? default`, an empty `catch`, a placeholder value) → let the failure surface
  where the input is missing.
- **A comment explaining why a case is special** → fix the cause, and delete the case and comment
  together.
- **Stored state that copies a read** → read it.
