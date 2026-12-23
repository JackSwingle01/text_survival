#!/usr/bin/env python3
"""cleanup_proof.py on throwaway git repos: python3 .github/scripts/cleanup_proof_test.py

Covers what needs no build: Markdown-only changes pass as docs, a path a cleanup may never touch is
rejected whatever else changed, --allow lets a named allowance file through, and an empty branch is
rejected. The comments and refactor classes
build the game, so they are proven on real branches instead (the cleanup workflow's own runs).
"""

import json
import os
import subprocess
import sys
import tempfile
import unittest

PROOF = os.path.join(os.path.dirname(os.path.abspath(__file__)), "cleanup_proof.py")


ALLOWANCE = ".github/parentheticals-allowed.txt"


def git(repo, *args):
    subprocess.run(["git", "-C", repo, *args], check=True, capture_output=True)


class CleanupProofTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.repo = os.path.join(self.tmp.name, "repo")
        os.makedirs(self.repo)
        git(self.repo, "init", "-q", "-b", "main")
        git(self.repo, "config", "user.email", "test@example.com")
        git(self.repo, "config", "user.name", "test")
        self.write("README.md", "a\n")
        self.write("documentation/decisions/2026-01-01-x.md", "decided\n")
        self.write("rebuild/Sim/Work.cs", "class Work {}\n")
        self.commit("base")
        git(self.repo, "tag", "base")

    def tearDown(self):
        self.tmp.cleanup()

    def write(self, path, text):
        full = os.path.join(self.repo, path)
        os.makedirs(os.path.dirname(full), exist_ok=True)
        with open(full, "w") as f:
            f.write(text)

    def commit(self, message):
        git(self.repo, "add", "-A")
        git(self.repo, "commit", "-q", "--allow-empty", "-m", message)

    def prove(self, *args):
        out = os.path.join(self.tmp.name, "out")
        r = subprocess.run(
            [sys.executable, PROOF, "--base", "base", "--out", out, *args],
            cwd=self.repo,
            capture_output=True,
            text=True,
        )
        with open(os.path.join(out, "result.json")) as f:
            return r.returncode, json.load(f)

    def test_markdown_only_passes_as_docs(self):
        self.write("README.md", "b\n")
        self.commit("docs")
        code, result = self.prove()
        self.assertEqual((code, result["class"], result["passed"]), (0, "docs", True))

    def test_a_decision_record_is_never_a_cleanup(self):
        self.write("documentation/decisions/2026-01-01-x.md", "undecided\n")
        self.commit("rewrite a decision")
        code, result = self.prove()
        self.assertEqual((code, result["class"]), (1, "rejected"))
        self.assertIn("documentation/decisions/2026-01-01-x.md", result["reasons"][0])

    def test_a_forbidden_path_rejects_the_whole_change(self):
        self.write("README.md", "b\n")
        self.write(".github/scripts/cleanup_proof.py", "pass\n")
        self.commit("docs and the proof itself")
        code, result = self.prove()
        self.assertEqual((code, result["class"]), (1, "rejected"))

    def test_an_allowance_change_is_refused_by_default(self):
        self.write("README.md", "b\n")
        self.write(ALLOWANCE, "1 README.md\n")
        self.commit("docs and the allowance")
        code, result = self.prove()
        self.assertEqual((code, result["class"]), (1, "rejected"))
        self.assertIn(ALLOWANCE, result["reasons"][0])

    def test_an_allowed_allowance_file_leaves_the_rest_to_be_proved(self):
        self.write("README.md", "b\n")
        self.write(ALLOWANCE, "1 README.md\n")
        self.commit("docs and the allowance")
        code, result = self.prove("--allow", ALLOWANCE)
        self.assertEqual((code, result["class"], result["passed"]), (0, "docs", True))
        self.assertIn(ALLOWANCE, " ".join(result["reasons"]))

    def test_allowing_one_file_allows_no_other(self):
        self.write(ALLOWANCE, "1 README.md\n")
        self.write(".github/scripts/cleanup_proof.py", "pass\n")
        self.commit("the allowance and the proof itself")
        code, result = self.prove("--allow", ALLOWANCE)
        self.assertEqual((code, result["class"]), (1, "rejected"))
        self.assertIn(".github/scripts/cleanup_proof.py", result["reasons"][0])

    def test_content_numbers_are_behaviour(self):
        self.write("rebuild/Sim/Content/fire.json", "{}\n")
        self.commit("content")
        self.assertEqual(self.prove()[1]["class"], "rejected")

    def test_no_change_is_rejected(self):
        self.commit("nothing")
        code, result = self.prove()
        self.assertEqual((code, result["class"]), (1, "rejected"))


if __name__ == "__main__":
    unittest.main()
