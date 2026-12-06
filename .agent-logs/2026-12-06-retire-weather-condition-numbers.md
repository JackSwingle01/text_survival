# Retire weather-condition-numbers (#817)

Hypothesis: the list is empty, so deleting `WeatherConditionNumbers` and the ratchet section changes nothing the check sees.
Result: WhereThingsGoTests all green (13); `ratchets.py list` runs.
