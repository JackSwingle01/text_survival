# No ticket: Workflow agents run on Opus 5.6 and Sonnet 5.6

Hypothesis:
- Changes: the model IDs in `.github/workflows/`
- Affects: every agent workflow that runs Opus or Sonnet; Haiku steps stay on 5.5, the current Haiku
- Stays green: `./run lint`
- First red: none, no test reads the model IDs
