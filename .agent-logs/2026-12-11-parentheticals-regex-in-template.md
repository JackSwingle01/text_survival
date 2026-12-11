# parentheticals.py: regexes inside template `${}`

Hypothesis: `skip_template`'s `${}` loop has no notion of a regex, so the `'` in `/'/g` opens a string
that runs to end of line, the braces close at the wrong `}`, and backticks pair wrongly from there.
Fix: one `skip_regex` shared by the main loop and the `${}` loop, which now tracks the last
significant character to tell a regex from a division.

- Red first: two new cases (shots.mjs's `replace(/'/g, '"')` shape; a class holding `/`, `'`, `}` and
  an escaped backtick) failed; a division case passed before and after.
- Revised: expected the fix to surface asides in shots.mjs needing an allowance → #954 had already
  removed them by hand; shots.mjs now reads 163 comment lines instead of 99, none with a parenthetical,
  and no in-scope JS file's count changed. `check` stays green with no allowance added.
- `skip_regex` also returns at an unterminated regex's newline instead of past it, so the line count
  no longer drops a line there.
