#!/usr/bin/env python3
"""doc_dates.py on throwaway git repos: python3 .github/scripts/doc_dates_test.py"""
import datetime
import os
import shutil
import subprocess
import sys
import tempfile
import unittest

SCRIPT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "doc_dates.py")


class DocDatesTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.repo = self.tmp.name
        os.makedirs(os.path.join(self.repo, ".github/scripts"))
        shutil.copy(SCRIPT, os.path.join(self.repo, ".github/scripts/doc_dates.py"))
        self.git("init", "-q", "-b", "main")
        self.git("config", "user.email", "test@example.com")
        self.git("config", "user.name", "test")

    def tearDown(self):
        self.tmp.cleanup()

    def git(self, *args, date=None):
        env = dict(os.environ)
        if date:
            env["GIT_COMMITTER_DATE"] = env["GIT_AUTHOR_DATE"] = f"{date}T12:00:00"
        subprocess.run(["git", "-C", self.repo, *args], check=True, capture_output=True, env=env)

    def write(self, path, text):
        full = os.path.join(self.repo, path)
        os.makedirs(os.path.dirname(full), exist_ok=True)
        with open(full, "w") as f:
            f.write(text)

    def read(self, path):
        with open(os.path.join(self.repo, path)) as f:
            return f.read()

    def commit(self, message, date):
        self.git("add", "-A")
        self.git("commit", "-q", "-m", message, date=date)

    def run_script(self, *args):
        return subprocess.run([sys.executable, ".github/scripts/doc_dates.py", *args], cwd=self.repo,
                              capture_output=True, text=True)

    def test_the_line_takes_the_last_change_and_ignores_itself_and_skipped_commits(self):
        doc = "documentation/rebuild/2026-01-01-plan.md"
        self.write(doc, "# Plan\n\nfirst\n")
        self.commit("write", "2026-01-01")
        self.write(doc, "# Plan\n\nsecond\n")
        self.commit("edit", "2026-01-05")
        self.run_script("fix")
        self.assertEqual(self.read(doc), "Last modified: 2026-01-05\n\n# Plan\n\nsecond\n")
        self.commit("dates", "2026-01-09")
        self.write(doc, "# Plan\n\nsecond, moved links\n")
        self.commit("move\n\nDoc-dates: skip", "2026-01-10")
        self.run_script("fix")
        self.assertTrue(self.read(doc).startswith("Last modified: 2026-01-05\n"))
        self.assertEqual(self.run_script("check").returncode, 0)

    def test_a_rename_alone_keeps_the_date(self):
        self.write("documentation/rebuild/2026-01-01-a.md", "# A\n")
        self.commit("write", "2026-01-01")
        os.makedirs(os.path.join(self.repo, "documentation/old"))
        self.git("mv", "documentation/rebuild/2026-01-01-a.md", "documentation/old/2026-01-01-a.md")
        self.commit("move", "2026-02-01")
        self.run_script("fix")
        self.assertTrue(self.read("documentation/old/2026-01-01-a.md").startswith("Last modified: 2026-01-01\n"))

    def test_check_names_an_undated_doc_and_a_missing_line(self):
        self.write("documentation/rebuild/plan.md", "Last modified: 2026-01-01\n\n# Plan\n")
        self.write("documentation/notes.md", "# Notes\n")
        self.write("documentation/ui-rules.md", "Last modified: 2026-01-01\n\n# Rules\n")
        self.commit("write", "2026-01-01")
        r = self.run_script("check")
        self.assertEqual(r.returncode, 1)
        self.assertIn("documentation/rebuild/plan.md: not dated", r.stdout)
        self.assertIn("documentation/notes.md: not evergreen", r.stdout)
        self.assertIn("documentation/notes.md: the first line", r.stdout)
        self.assertNotIn("ui-rules", r.stdout)

    def test_paths_named_limit_fix_and_check_to_those_docs(self):
        named = "documentation/rebuild/2026-01-01-named.md"
        other = "documentation/rebuild/2026-01-01-other.md"
        self.write(named, "# Named\n")
        self.write(other, "# Other\n")
        self.commit("write", "2026-01-01")
        self.write(named, "# Named\n\nedited\n")
        self.write(other, "# Other\n\nedited\n")
        self.run_script("fix", "--since", "HEAD", named)
        today = datetime.date.today().isoformat()
        self.assertEqual(self.read(named), f"Last modified: {today}\n\n# Named\n\nedited\n")
        self.assertEqual(self.read(other), "# Other\n\nedited\n")
        self.assertEqual(self.run_script("check", named).returncode, 0)
        self.assertEqual(self.run_script("check", other).returncode, 1)


if __name__ == "__main__":
    unittest.main()
