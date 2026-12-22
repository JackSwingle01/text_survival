# Fire glow shows only as relief (#1129)

Hypothesis: scaling `warm` in `feelOf` by how cold the air feels without the fire, and zeroing it while sweating or hyperthermic, removes the "too hot" read on mild days.

Built on the light lane. The overheating effect is named `Hyperthermia` in effects.json, not `Hyperthermic`; the code uses that name. `NOTHING` needed a `totalF`, or `frost` went NaN.

Not done: the `nightfire` shot check. The shot needs the wasm SDK. Its feels-like-without-fire is cold, so `warm` is unchanged there by the test.
