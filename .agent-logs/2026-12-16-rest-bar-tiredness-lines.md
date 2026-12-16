# The rest bar falls along the Sim's own tiredness lines (#1133)

Hypothesis: every place that shows rest reads one function, `ViewBuilder.Rested`, through `VitalDto` and `BodyDto.RestedPct`: the Survival panel, the phone strip, the Body drawer, the CLI's `rest:` and `rested:` lines and LiveView. Remapping it there, and giving the rest vital Want/Need lines as company's has, reaches all of them with no page change. Today it is `1 - debt / 48 h`, so a day awake reads 50% and the bar turns amber only at about 31 h.
Revised: scouted inline rather than by a sub-agent. The blast radius was one function with three readers, found by grep.
Revised: the mapping moved from the Sim's `SleepDebt.RestedPct` to the Host. It is display only, and the Sim used it nowhere else. The thresholds are read from `SleepDebt`: Want = `WakingDayMinutes`, Need = `OnsetMinutes`, Exhausted = `CollapseOnsetMinutes`, the same three `Priorities.RestPriority` turns at.
Revised: exactly at the Want line the bar reads 50% and stays uncoloured. The page's `vitalLevel` is strict `<`, as for company, and that strictness is what keeps the Need line at 35% amber, as the ticket asks. The bar turns amber one minute past Want, while the Sim's Want starts at the line itself. That difference was left as is.
Revised: skipped the adversarial design review sub-agent, since the ticket fixes the design down to the numbers.
