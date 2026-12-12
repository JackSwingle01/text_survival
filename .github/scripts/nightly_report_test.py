#!/usr/bin/env python3
"""nightly_report.py against job folders built here: python3 .github/scripts/nightly_report_test.py

Oracle: the formats nightly.yml writes (dotnet test's trx; the web job's .check files) and the
report's promises in its docstring: each failure named with its replay command, a job folder with
no results reported as failed before any check ran, exit 3 when nothing failed.
"""

import contextlib
import io
import os
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import nightly_report  # noqa: E402

TRX = """<?xml version="1.0"?>
<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010"><Results>
<UnitTestResult testName="Survival.Tests.Foo.Bar(seed: 1)" outcome="{outcome}"><Output><ErrorInfo>
<Message>expected 1 CsCheck_Seed=abc123</Message><StackTrace>at Foo.Bar</StackTrace></ErrorInfo></Output></UnitTestResult>
</Results></TestRun>"""


def write(root, rel, text):
    path = os.path.join(root, rel)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        f.write(text)


def report(root, needs=None):
    out = io.StringIO()
    with contextlib.redirect_stdout(out):
        code = nightly_report.main(root, needs)
    return code, out.getvalue()


class NightlyReport(unittest.TestCase):
    def setUp(self):
        self.root = tempfile.mkdtemp()

    def test_a_failed_web_check_is_named_with_its_replay_and_output(self):
        write(
            self.root,
            "web/shots-all-phone.check",
            "failed\nnode shots.mjs web-out/wwwroot --all --phone\n  fire-390x664: the page scrolls\n",
        )
        write(self.root, "web/shots-run-replay.check", "passed\nnode shots.mjs web-out/wwwroot --run --replay\n")
        code, body = report(self.root)
        self.assertEqual(code, 0)
        self.assertIn("## web: 1 failing", body)
        self.assertIn("### `shots-all-phone`\n\n```bash\nnode shots.mjs web-out/wwwroot --all --phone\n```", body)
        self.assertIn("fire-390x664: the page scrolls", body)
        self.assertNotIn("shots-run-replay", body)
        self.assertNotIn("failed before any check ran", body)

    def test_a_failed_test_keeps_its_dotnet_replay_with_the_seed(self):
        write(self.root, "slow/nightly.trx", TRX.format(outcome="Failed"))
        code, body = report(self.root)
        self.assertEqual(code, 0)
        self.assertIn(
            "CsCheck_Seed=abc123 dotnet test text_survival.sln -c Release "
            '--filter "FullyQualifiedName~Survival.Tests.Foo.Bar"',
            body,
        )
        self.assertIn("at Foo.Bar", body)

    def test_a_job_that_wrote_nothing_failed_before_any_check_ran(self):
        os.makedirs(os.path.join(self.root, "web"))
        write(self.root, "slow/nightly.trx", TRX.format(outcome="Passed"))
        code, body = report(self.root)
        self.assertEqual(code, 0)
        self.assertIn("## web\n\nNo results were written: the job failed before any check ran.", body)
        self.assertNotIn("## slow", body)

    def test_a_clean_quick_durations_night_is_no_section(self):
        # The quick-durations job's breaches file, written by test_durations.py, on a night with none.
        trx = os.path.join(self.root, "run.trx")
        write(
            self.root,
            "run.trx",
            TRX.format(outcome="Passed").replace('outcome="Passed"', 'outcome="Passed" duration="00:00:01.0000000"'),
        )
        breaches = os.path.join(self.root, "quick-durations", "breaches.trx")
        os.makedirs(os.path.dirname(breaches))  # the report job makes every job's folder, results or none
        subprocess.run(
            [
                sys.executable,
                os.path.join(HERE, "test_durations.py"),
                "--max-seconds",
                "5",
                "--failed-trx",
                breaches,
                trx,
            ],
            check=True,
            capture_output=True,
        )
        os.remove(trx)
        write(self.root, "slow/nightly.trx", TRX.format(outcome="Failed"))
        code, body = report(self.root)
        self.assertEqual(code, 0)
        self.assertNotIn("quick-durations", body)

    def test_a_job_that_failed_with_no_failing_test_is_named(self):
        # Its tests passed and its results uploaded, then a later step (the upload, say) failed the job.
        write(self.root, "web/shots-run-replay.check", "passed\nnode shots.mjs\n")
        write(self.root, "slow/nightly.trx", TRX.format(outcome="Passed"))
        needs = {"test": {"result": "success"}, "web": {"result": "failure"}}
        code, body = report(self.root, needs)
        self.assertEqual(code, 0)
        self.assertIn("## Jobs that failed outside their tests", body)
        self.assertIn("- `web` ended failure", body)
        self.assertNotIn("`test`", body)

    def test_a_failed_job_already_shown_by_its_tests_is_not_named_again(self):
        write(self.root, "slow/nightly.trx", TRX.format(outcome="Failed"))
        code, body = report(self.root, {"test": {"result": "failure"}})
        self.assertEqual(code, 0)
        self.assertNotIn("failed outside their tests", body)

    def test_a_failed_matrix_job_already_shown_by_one_of_its_folders_is_not_named_again(self):
        # A matrix job uploads a folder per entry (states-1, states-2...): its needs result is the job's.
        write(self.root, "states-2/shots-all-phone-2.check", "failed\nnode shots.mjs --all --phone --shard 2/4\n")
        write(self.root, "states-1/shots-all-phone-1.check", "passed\nnode shots.mjs --all --phone --shard 1/4\n")
        code, body = report(self.root, {"states": {"result": "failure"}})
        self.assertEqual(code, 0)
        self.assertIn("## states-2: 1 failing", body)
        self.assertNotIn("failed outside their tests", body)

    def test_nothing_failed_exits_3(self):
        write(self.root, "slow/nightly.trx", TRX.format(outcome="Passed"))
        write(self.root, "web/shots-run-replay.check", "passed\nnode shots.mjs\n")
        self.assertEqual(report(self.root)[0], 3)
        self.assertEqual(report(self.root, {"web": {"result": "success"}, "npc-bench": {"result": "skipped"}})[0], 3)


if __name__ == "__main__":
    unittest.main()
