# Here is for looking; one dock button, one menu (follow-up to #866)

Asked by Jack on #866: "the here menu is supposed to be info only and there should be one menu per button on the right
panel if it needs one". #866's `asked-menu` shot showed Sura's verbs inside the Here drawer, because a dock button for a
feature with a menu opened Here expanded to that feature (#776's design, PR #825).

Hypothesis: a `feature` drawer kind (one feature's menu, keyed by kind and name) for every dock button that opened Here,
Items included; Here keeps only facts (fire state, each feature with its conditions, the pile's contents, the story).
The rule goes in `documentation/ui-rules.md`.

- Revised: the drawer was keyed by the feature's index → by kind and name, since the list shifts as a pile empties.
- Revised: the Camp drawer's row that opened the fire popup breaks "a menu never reaches across to another button's
  actions" → removed; the Fire button is its one way in.
- Revised: the buried, frozen-in and occupied shots were moved to the feature drawer to keep their refusals → those
  features have one action, which is its own dock button carrying the refusal, so no menu exists; they stay on Here,
  which shows their conditions.
- Started on #866's branch; #866 merged meanwhile, so this is its own PR into main.
- Follow-up: the web build's save throws `TypeInitialization_Type, Survival.Save` on main (open PR #883 says it fixes it);
  it fills the steady run's output with console errors.
