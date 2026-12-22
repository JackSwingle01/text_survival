#!/usr/bin/env python3
"""comment_hygiene.py's history patterns and comment share: python3 .github/scripts/comment_hygiene_test.py"""

import os
import sys
import unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import comment_hygiene as c  # noqa: E402


def kinds(source):
    return [kind for _, kind, _ in c.history(source)]


class History(unittest.TestCase):
    def test_catches_history(self):
        source = "\n".join(
            [
                "// old game: the pack fed on nothing (bug, fixed).",
                "/// Old WoodedAreaFeature.Update regrew it. Seed 123's packs ate it out.",
                'var x = "seed 7 old game"; // a string is not a comment',
                "// body review A5, decided 2026-11-21",
            ]
        )
        found = c.history(source)
        self.assertIn("the old game", kinds(source))
        self.assertIn("a name from the old code", kinds(source))
        self.assertIn("a seed number", kinds(source))
        self.assertIn("a date", kinds(source))
        self.assertNotIn(3, [number for number, _, _ in found])

    def test_leaves_design_alone(self):
        source = "\n".join(
            [
                "/// Adds the tile; true if it was not there before.",
                "/// Old bones carry the cause their owner died of.",
                "/// Need with the fat short of the target it is used to.",
                "/// See documentation/decisions/2026-11-21-no-effect-needs-a-missing-treatment.md.",
                "// Hash the seed before mixing in k, or one seed's front 0 is the next seed's front 1.",
            ]
        )
        self.assertEqual(c.history(source), [])

    def test_used_to_as_history(self):
        self.assertEqual(kinds("// The pile used to hold fuel."), ["'used to'"])


class Share(unittest.TestCase):
    def test_counts_comment_lines_over_non_blank_lines(self):
        source = "// why\nint a;\n\nint b; // and why\nint c;\nint d;\n"
        self.assertEqual(c.share(source)[:3], (2, 5, 40))

    def test_three_lines_are_always_allowed(self):
        self.assertTrue(c.share("// a\n// b\n// c\nint x;\n")[3])
        self.assertFalse(c.share("// a\n// b\n// c\n// d\nint x;\n")[3])

    def test_ten_percent_is_within(self):
        source = "".join("// c\n" if i < 4 else "int x;\n" for i in range(40))
        self.assertTrue(c.share(source)[3])
        self.assertFalse(c.share("// c\n" + source)[3])


class Scope(unittest.TestCase):
    def test_sim_sources_only(self):
        self.assertTrue(c.in_scope("rebuild/Sim/Core/World.cs"))
        self.assertFalse(c.in_scope("rebuild/Sim/obj/Release/Gen.cs"))
        self.assertFalse(c.in_scope("rebuild/Sim.Tests/WorldTests.cs"))
        self.assertFalse(c.in_scope("rebuild/Sim/README.md"))


if __name__ == "__main__":
    unittest.main()
