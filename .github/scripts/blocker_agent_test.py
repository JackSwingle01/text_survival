#!/usr/bin/env python3
"""blocker_agent.py's rules and report against data shaped like GitHub's REST answers:
python3 .github/scripts/blocker_agent_test.py

Oracle: the cases that sat stuck in this repo (named on each test) and the promises in
blocker-agent.yml's header: what counts as stuck, when it counts, and that each item is mentioned when
it first shows and once more past 48 hours.
"""
import datetime as dt
import os
import sys
import unittest

os.environ.setdefault("GITHUB_REPOSITORY", "o/r")
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import blocker_agent as sw  # noqa: E402

NOW = dt.datetime(2026, 12, 3, 12, 0, tzinfo=dt.timezone.utc)
BOT = "github-actions[bot]"


def ago(hours):
    return sw.iso(NOW - dt.timedelta(hours=hours))


def issue(n=1, labels=(), **kw):
    return {"number": n, "title": f"Issue {n}", "labels": [{"name": name} for name in labels], **kw}


def comment(body, user=BOT, hours=10, cid=7, assoc="NONE"):
    return {"id": cid, "body": body, "user": {"login": user}, "created_at": ago(hours), "author_association": assoc}


PARK = "Merge #463, then remove `needs-user` to requeue.\n\n<sub>Issue triage · remove `needs-user` to requeue</sub>"


class Parked(unittest.TestCase):
    # #464: parked on "merge #463"; #463 merged 3 minutes later.
    def test_note_whose_refs_all_closed_is_a_candidate(self):
        c = sw.parked_candidate(issue(464, ["needs-user"]), [comment(PARK)], {463: {"state": "closed"}})
        self.assertEqual((c["number"], c["key"], [r["number"] for r in c["refs"]]), (464, "note:7", [463]))

    def test_open_ref_is_not(self):
        self.assertIsNone(sw.parked_candidate(issue(464, ["needs-user"]), [comment(PARK)], {463: {"state": "open"}}))

    def test_note_without_refs_is_not(self):
        note = "Should criterion 5 come out? · remove `needs-user` to requeue"
        self.assertIsNone(sw.parked_candidate(issue(126, ["needs-user"]), [comment(note)], {}))

    def test_a_persons_reply_after_the_note_leaves_it_to_them(self):
        comments = [comment(PARK, hours=10), comment("Decided: ...", user="jack", hours=5, assoc="OWNER")]
        self.assertIsNone(sw.parked_candidate(issue(464, ["needs-user"]), comments, {463: {"state": "closed"}}))

    def test_without_needs_user_is_not(self):
        self.assertIsNone(sw.parked_candidate(issue(464), [comment(PARK)], {463: {"state": "closed"}}))

    # #78: a map whose 17 children are closed.
    def test_map_with_every_child_closed(self):
        m = sw.finished_map(issue(78, sub_issues_summary={"total": 17, "completed": 17}))
        self.assertEqual(m["key"], "map:17")
        self.assertIsNone(sw.finished_map(issue(49, sub_issues_summary={"total": 12, "completed": 1})))
        self.assertIsNone(sw.finished_map(issue(5, sub_issues_summary={"total": 0, "completed": 0})))


class Answered(unittest.TestCase):
    # #387: "Decided with Jack (2026-11-29)" is its newest comment, and it is still parked.
    def test_decision_a_day_old(self):
        a = sw.answered(issue(387, ["needs-user"]), [comment("Decided with Jack (2026-11-29): x", "jack", 30, assoc="OWNER")], NOW)
        self.assertEqual(a["key"], "answered:387")

    def test_too_fresh_a_note_or_a_bot_is_not(self):
        i = issue(387, ["needs-user"])
        self.assertIsNone(sw.answered(i, [comment("Decided: x", "jack", 3, assoc="OWNER")], NOW))
        self.assertIsNone(sw.answered(i, [comment("This is now a ticket on the map.", "jack", 30, assoc="OWNER")], NOW))
        self.assertIsNone(sw.answered(i, [comment("Decided: x", BOT, 30)], NOW))
        self.assertIsNone(sw.answered(i, [comment("Decided: x", "stranger", 30, assoc="NONE")], NOW))


def pr(n=435, draft=False, labels=(), repo=sw.REPO):
    return {"number": n, "draft": draft, "labels": [{"name": x} for x in labels], "updated_at": ago(1),
            "title": f"PR {n}", "head": {"ref": f"{n}-x", "sha": "abc", "repo": {"full_name": repo}}}


MERGE = {"parents": [1, 2], "commit": {"message": "Merge remote-tracking branch 'origin/main' into 435-x"}}


def ci(conclusion="failure", hours=3, name="CI", status="completed"):
    return {"id": 9, "name": name, "status": status, "conclusion": conclusion, "created_at": ago(hours + 0.2),
            "updated_at": ago(hours)}


class RedFromMerge(unittest.TestCase):
    # #435, #466, #467: red on the comment ratchet after the resolver merged main, 12 to 22 hours.
    def test_merge_of_main_red_for_hours(self):
        c = sw.red_from_merge(pr(), MERGE, [ci()], False, NOW)
        self.assertEqual((c["number"], c["branch"], c["run"]), (435, "435-x", 9))

    def test_not_yet_two_hours(self):
        self.assertIsNone(sw.red_from_merge(pr(), MERGE, [ci(hours=1)], False, NOW))

    def test_red_on_its_own_commit_is_the_author_s(self):
        own = {"parents": [1], "commit": {"message": "Review fixes"}}
        self.assertIsNone(sw.red_from_merge(pr(), own, [ci()], False, NOW))

    def test_left_alone(self):
        self.assertIsNone(sw.red_from_merge(pr(draft=True), MERGE, [ci()], False, NOW))
        self.assertIsNone(sw.red_from_merge(pr(labels=["needs-user"]), MERGE, [ci()], False, NOW))
        self.assertIsNone(sw.red_from_merge(pr(repo="fork/r"), MERGE, [ci()], False, NOW))
        self.assertIsNone(sw.red_from_merge(pr(), MERGE, [ci()], True, NOW))

    def test_latest_ci_decides(self):
        runs = [ci("failure", hours=5), {**ci("success", hours=3), "created_at": ago(3.1)}]
        self.assertIsNone(sw.red_from_merge(pr(), MERGE, runs, False, NOW))
        self.assertIsNone(sw.red_from_merge(pr(), MERGE, [ci(name="Claude Review")], False, NOW))


def run(conclusion, hours, status="completed"):
    return {"id": 1, "name": "Nightly", "status": status, "conclusion": conclusion, "created_at": ago(hours),
            "html_url": "u", "head_branch": "main"}


class Nightly(unittest.TestCase):
    # 12-02: no nightly ran at all.
    def test_dispatch_after_thirty_hours(self):
        self.assertTrue(sw.nightly([run("failure", 31)], NOW)[0])
        self.assertFalse(sw.nightly([run("failure", 20)], NOW)[0])
        self.assertTrue(sw.nightly([], NOW)[0])

    # 11-28 to 12-01: failed every night.
    def test_red_streak(self):
        _, r = sw.nightly([run("failure", h) for h in (10, 34, 58)], NOW)
        self.assertIn("3 runs in a row", r["text"])
        self.assertIsNone(sw.nightly([run("failure", 10), run("success", 34), run("failure", 58)], NOW)[1])
        self.assertIsNotNone(sw.nightly([run("failure", h) for h in (10, 34, 58)] + [run("cancelled", 20)], NOW)[1])


class Agents(unittest.TestCase):
    # #363: the resolver failed on it five times in 12 hours.
    def test_resolver_repeats(self):
        found = sw.resolver_repeats(["#363"] * 5 + ["#369"] * 2 + ["select"])
        self.assertEqual([f["key"] for f in found], ["resolver:363"])

    def test_build_silent(self):
        self.assertIsNotNone(sw.build_silent([run("failure", h) for h in (1, 3, 5)], NOW))
        self.assertIsNone(sw.build_silent([run("failure", 1), run("failure", 3), run("success", 5)], NOW))
        self.assertIsNone(sw.build_silent([run("failure", h) for h in (1, 13, 15)], NOW))

    def test_hand_claim(self):
        i = issue(5, ["agent-working"])
        self.assertIsNotNone(sw.stale_claim(i, "jack", ago(30), None, NOW))
        self.assertIsNone(sw.stale_claim(i, "jack", ago(30), ago(2), NOW))
        self.assertIsNone(sw.stale_claim(i, BOT, ago(30), None, NOW))

    def test_waiting_run(self):
        self.assertIsNotNone(sw.waiting_run({**run(None, 2), "status": "action_required"}, NOW))
        self.assertIsNone(sw.waiting_run({**run(None, 0.5), "status": "action_required"}, NOW))

    def test_unblocked(self):
        closed = {"state": "closed", "closed_at": ago(3)}
        self.assertTrue(sw.unblocked(issue(352, ["blocked"]), [closed], NOW))
        self.assertFalse(sw.unblocked(issue(352, ["blocked"]), [{"state": "closed", "closed_at": ago(0.1)}], NOW))
        self.assertFalse(sw.unblocked(issue(352, ["blocked"]), [closed, {"state": "open"}], NOW))


class Pages(unittest.TestCase):
    # gh api --paginate prints one object per page; the runs of every page are wanted.
    def test_items_of_every_page(self):
        out = '{"total_count": 3, "workflow_runs": [{"id": 1}, {"id": 2}]}\n{"total_count": 3, "workflow_runs": [{"id": 3}]}'
        self.assertEqual([r["id"] for r in sw.items_of(out, "workflow_runs")], [1, 2, 3])
        self.assertEqual(sw.items_of('{"jobs": []}', "jobs"), [])


class Report(unittest.TestCase):
    ITEM = {"key": "nightly-red", "since": ago(5), "text": "red"}

    def plan(self, state, items=None, judged=(), fixed=(), at=NOW):
        scan = {"report": [dict(i) for i in (items or [self.ITEM])], "judge": [{"number": 78, "key": "map:17"}]}
        return sw.plan_report(scan, list(judged), list(fixed), state, at)

    def test_mentioned_when_new_then_past_48_hours_then_never(self):
        _, _, mention, state = self.plan({})
        self.assertEqual(len(mention), 1)
        _, _, mention, state = self.plan(state, at=NOW + dt.timedelta(hours=1))
        self.assertEqual(mention, [])
        _, _, mention, state = self.plan(state, at=NOW + dt.timedelta(hours=44))
        self.assertEqual(len(mention), 1)
        _, _, mention, state = self.plan(state, at=NOW + dt.timedelta(hours=50))
        self.assertEqual(mention, [])

    def test_gone_items_drop_out_of_state(self):
        _, _, _, state = self.plan({})
        items, _, _, state = self.plan(state, items=[{"key": "other", "text": "x"}])
        self.assertEqual(list(state["items"]), ["other"])

    def test_judged_and_fixed_are_remembered(self):
        _, done, _, state = self.plan({}, judged=[{"number": 78, "verdict": "done", "note": "all closed"}],
                                      fixed=[{"number": 435, "sha": "abc", "outcome": "fixed", "note": "n"}])
        self.assertEqual((state["judged"], state["fixed"]), ({"78": "map:17"}, {"435": "abc"}))
        self.assertEqual(len(done), 2)

    def test_state_round_trips_through_the_body(self):
        items, done, _, state = self.plan({})
        body = sw.render(items, done, state, NOW, "u")
        self.assertEqual(sw.read_state({"body": body}), state)


if __name__ == "__main__":
    unittest.main()
