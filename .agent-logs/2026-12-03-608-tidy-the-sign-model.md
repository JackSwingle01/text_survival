# 608 Tidy the sign model

- Affects: LocationFeatureKind.Sign/Item (reserved, switch arms in LocationFeatures, Signs, Verbs, Conditions, Fauna), SignKind.RavensOver (Signs, Report), LocationDef.Stories and the `{story}` slot (Content, Map.DiscoveryText, locations.json, the forage-before-152 fixture copy).
- Hypothesis: deleting them changes nothing else; ravens stay agents and Report's other sightings are untouched.
Revised: the forage-before-152 fixture is parsed strictly, so it needed `stories` removed too. The ravens test's "no sign" check had to be narrowed to agent-kind signs, since the wolves' prints are a sign on that tile.
