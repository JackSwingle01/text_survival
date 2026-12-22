# The comment limit moves from the test suite to lint

Hypothesis: about 85 of 475 work logs revise after `CommentHygieneTests` failed, steady at 10-29% of
logs every five days since 2026-11-21. Agents run only the test classes in hand each cycle, so they meet
the limit at the fast suite or on CI, after the comments are written. As a lint step the pre-commit hook
runs, it fails at commit time in milliseconds with no build.

Seams chosen:
- `.github/scripts/comment_hygiene.py` holds both rules, the history patterns and the 10% share, and
  reads comments with `parentheticals.py`'s `comment_lines`, so there is one Python C# comment reader.
- The per-file ceilings move from a C# dictionary to `.github/comment-share-allowed.txt`, with paths,
  beside `parentheticals-allowed.txt`. `lower`, run by `./run lint --fix`, drops a file under the limit
  and lowers a ceiling to the file's share, so taking a file off the list is no longer a hand step.
- `CodeOnly`, which six architecture tests use, stays in C# as `CSharpSource`.

Checked: on the tree as it stands the Python share equals every listed C# ceiling but `Sim.cs` (24%
against 27, now lowered), no unlisted file is over the limit and no comment records history, as the C#
test found. A commit pushing `Weather.cs` over its ceiling fails in the hook; one trimming it under the
limit takes it off the list and stages the list.

Revised: matching per comment line, where the C# matched whole comment spans → the same here, since no
Sim file holds a block comment; a multi-line block comment would be matched line by line.
Revised: Python's `re` has no variable-width lookbehind for "is used to" → the phrase before the match is
checked on its own.
