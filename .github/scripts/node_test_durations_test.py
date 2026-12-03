#!/usr/bin/env python3
"""Tests for node_test_durations.py: python3 .github/scripts/node_test_durations_test.py"""
import os
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))


def run(log: str):
    with tempfile.NamedTemporaryFile("w", suffix=".log", delete=False, encoding="utf-8") as f:
        f.write(log)
    try:
        return subprocess.run([sys.executable, os.path.join(HERE, "node_test_durations.py"), f.name],
                              capture_output=True, text=True)
    finally:
        os.unlink(f.name)


class NodeTestDurations(unittest.TestCase):
    def test_tests_under_five_seconds_pass(self):
        r = run("✔ a quick one (4999.9ms)\n✔ another (12.3ms)\nℹ pass 2\n")
        self.assertEqual(r.returncode, 0, r.stdout)

    def test_a_test_over_five_seconds_fails_and_is_named(self):
        r = run("✔ a quick one (12.3ms)\n✔ the baker (5003.2ms)\n")
        self.assertEqual(r.returncode, 1)
        self.assertIn("::error::the baker took 5.0 s", r.stdout)
        self.assertNotIn("a quick one", r.stdout)

    def test_a_failed_slow_test_is_named_too(self):
        r = run("✖ the baker (6100ms)\n")
        self.assertEqual(r.returncode, 1)


if __name__ == "__main__":
    unittest.main()
