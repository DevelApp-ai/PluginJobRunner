from __future__ import annotations

import importlib.util
import json
import os
import re
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

ROOT = Path(__file__).resolve().parents[1]
SCRIPT = ROOT / ".github/scripts/reconcile_all_ok.py"
SPEC = importlib.util.spec_from_file_location("reconcile_all_ok", SCRIPT)
assert SPEC and SPEC.loader
reconcile = importlib.util.module_from_spec(SPEC)
sys.modules[SPEC.name] = reconcile
SPEC.loader.exec_module(reconcile)

SHA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"
OTHER_SHA = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb"
REPO = "DevelApp-ai/PluginJobRunner"


def lane(
    name: str,
    conclusion: str | None,
    status: str = "completed",
    budget: bool = False,
    check_run_id: int = 1,
    job_id: int | None = 1,
) -> reconcile.Lane:
    return reconcile.Lane(name, status, conclusion, check_run_id, job_id, budget)


def raw_run(
    name: str,
    conclusion: str | None,
    check_run_id: int,
    *,
    status: str = "completed",
    job_id: int | None = None,
    head_sha: str = SHA,
) -> dict:
    return {
        "id": check_run_id,
        "name": name,
        "status": status,
        "conclusion": conclusion,
        "head_sha": head_sha,
        "details_url": (
            f"https://github.com/{REPO}/actions/runs/51752237542/job/"
            f"{check_run_id if job_id is None else job_id}"
        ),
    }


def green_pairs() -> list[reconcile.Lane]:
    result: list[reconcile.Lane] = []
    check_run_id = 1
    for _, local, hosted in reconcile.PAIR_SPECS:
        result.append(lane(local, "success", check_run_id=check_run_id, job_id=check_run_id))
        check_run_id += 1
        result.append(lane(hosted, "skipped", check_run_id=check_run_id, job_id=check_run_id))
        check_run_id += 1
    return result


def raw_green_pairs() -> list[dict]:
    result: list[dict] = []
    check_run_id = 1
    for _, local, hosted in reconcile.PAIR_SPECS:
        result.append(raw_run(local, "success", check_run_id))
        check_run_id += 1
        result.append(raw_run(hosted, "skipped", check_run_id))
        check_run_id += 1
    return result


class FakeApi:
    def __init__(
        self,
        runs: list[dict] | None = None,
        annotations: dict[int, list[dict]] | None = None,
        jobs: dict[int, dict] | None = None,
        comments: list[dict] | None = None,
        workflow_runs: list[dict] | None = None,
    ) -> None:
        self.repo = REPO
        self.runs = runs or []
        self.annotations = annotations or {}
        self.jobs = jobs or {}
        self.comments = comments or []
        self.workflow_runs = workflow_runs or []
        self.posts: list[tuple[str, dict]] = []
        self.get_calls: list[str] = []
        self.paged_calls: list[tuple[str, str | None]] = []

    def paged(self, path: str, collection_key: str | None = None) -> list:
        self.paged_calls.append((path, collection_key))
        if "/annotations" in path:
            match = re.search(r"/check-runs/(\d+)/annotations", path)
            assert match
            return self.annotations.get(int(match.group(1)), [])
        if "/check-runs" in path and collection_key == "check_runs":
            return self.runs
        if "/issues/" in path and "/comments" in path:
            return self.comments
        if "/actions/runs" in path and collection_key == "workflow_runs":
            return self.workflow_runs
        raise AssertionError(f"Unexpected paged path: {path}")

    def get(self, path: str):
        self.get_calls.append(path)
        match = re.search(r"/actions/jobs/(\d+)$", path)
        if match:
            return self.jobs[int(match.group(1))]
        raise AssertionError(f"Unexpected GET path: {path}")

    def post(self, path: str, payload: dict):
        self.posts.append((path, payload))
        if "/issues/" in path and "/comments" in path:
            self.comments.append(payload)
        return {"ok": True}


def budget_api(runs: list[dict], hosted_ids: list[int]) -> FakeApi:
    annotations = {
        check_run_id: [{"message": reconcile.BUDGET_ANNOTATION}]
        for check_run_id in hosted_ids
    }
    jobs = {
        check_run_id: {"steps": [], "runner_id": 0, "runner_name": ""}
        for check_run_id in hosted_ids
    }
    return FakeApi(runs=runs, annotations=annotations, jobs=jobs)


class VerdictMatrixTests(unittest.TestCase):
    def test_pair_table_is_exact(self):
        self.assertEqual(
            [
                ("build-and-test", "build-and-test-z13a", "build-and-test-hosted"),
                ("codeql-actions", "codeql-actions-z13a-linux", "codeql-actions-hosted"),
                ("codeql-csharp", "codeql-csharp-z13a-linux", "codeql-csharp-hosted"),
                ("all-ok", "all_ok", "all_ok-hosted"),
            ],
            list(reconcile.PAIR_SPECS),
        )

    def test_no_checks_is_pending_not_vacuous_green(self):
        verdict = reconcile.evaluate_lanes([])
        self.assertEqual("pending", verdict.state)
        self.assertIn("missing", verdict.description)

    def test_only_ignored_checks_is_pending(self):
        verdict = reconcile.evaluate_lanes([
            lane("reconcile-z13a-linux", "success"),
            lane("hosted-fallback-armed", "success"),
        ])
        self.assertEqual("pending", verdict.state)

    def test_one_real_green_lane_carries_every_required_pair(self):
        verdict = reconcile.evaluate_lanes(green_pairs())
        self.assertEqual("success", verdict.state, verdict.description)
        for pair_name, _, _ in reconcile.PAIR_SPECS:
            self.assertIn(pair_name, verdict.description)

    def test_each_required_pair_is_pending_when_absent(self):
        for absent_pair, _, _ in reconcile.PAIR_SPECS:
            with self.subTest(pair=absent_pair):
                lanes = [
                    item
                    for item in green_pairs()
                    if item.name not in {
                        local
                        for pair, local, hosted in reconcile.PAIR_SPECS
                        if pair == absent_pair
                        for local in (local, hosted)
                    }
                ]
                verdict = reconcile.evaluate_lanes(lanes)
                self.assertEqual("pending", verdict.state)
                self.assertIn(absent_pair, verdict.description)
                self.assertIn("missing", verdict.description)

    def test_hosted_green_can_carry_when_local_is_missing(self):
        for pair_name, local, hosted in reconcile.PAIR_SPECS:
            with self.subTest(pair=pair_name):
                by_name = {item.name: item for item in green_pairs()}
                by_name.pop(local)
                by_name[hosted] = lane(hosted, "success")
                verdict = reconcile._pair_verdict(pair_name, local, hosted, by_name)
                self.assertEqual("success", verdict.state)

    def test_required_pair_skipped_together_is_pending(self):
        lanes = green_pairs()
        pair_name, local, hosted = reconcile.PAIR_SPECS[0]
        lanes = [
            lane(local, "skipped") if item.name == local
            else lane(hosted, "skipped") if item.name == hosted
            else item
            for item in lanes
        ]
        verdict = reconcile.evaluate_lanes(lanes)
        self.assertEqual("pending", verdict.state)
        self.assertIn(pair_name, verdict.description)

    def test_queued_local_and_budget_hosted_is_pending(self):
        lanes = green_pairs()
        _, local, hosted = reconcile.PAIR_SPECS[0]
        lanes = [
            lane(local, None, status="queued") if item.name == local
            else lane(hosted, "failure", budget=True) if item.name == hosted
            else item
            for item in lanes
        ]
        verdict = reconcile.evaluate_lanes(lanes)
        self.assertEqual("pending", verdict.state)
        self.assertIn("budget-not-run", verdict.description)
        self.assertIn("queued", verdict.description)

    def test_real_local_failure_with_budget_hosted_is_red(self):
        lanes = green_pairs()
        _, local, hosted = reconcile.PAIR_SPECS[0]
        lanes = [
            lane(local, "failure") if item.name == local
            else lane(hosted, "failure", budget=True) if item.name == hosted
            else item
            for item in lanes
        ]
        verdict = reconcile.evaluate_lanes(lanes)
        self.assertEqual("failure", verdict.state)
        self.assertIn(local, verdict.description)

    def test_real_green_sibling_carries_despite_other_real_failure(self):
        lanes = green_pairs()
        _, local, hosted = reconcile.PAIR_SPECS[0]
        lanes = [
            lane(hosted, "failure") if item.name == hosted else item
            for item in lanes
        ]
        verdict = reconcile.evaluate_lanes(lanes)
        self.assertEqual("success", verdict.state, verdict.description)
        self.assertIn(local, verdict.description)

    def test_both_real_failures_are_red(self):
        lanes = green_pairs()
        _, local, hosted = reconcile.PAIR_SPECS[0]
        lanes = [
            lane(local, "failure") if item.name == local
            else lane(hosted, "timed_out") if item.name == hosted
            else item
            for item in lanes
        ]
        self.assertEqual("failure", reconcile.evaluate_lanes(lanes).state)

    def test_duplicate_check_name_fails_closed(self):
        lanes = green_pairs() + [lane("build-and-test-z13a", "failure")]
        verdict = reconcile.evaluate_lanes(lanes)
        self.assertEqual("failure", verdict.state)
        self.assertIn("duplicate", verdict.description)

    def test_unrelated_solo_failure_is_red(self):
        verdict = reconcile.evaluate_lanes(green_pairs() + [lane("extra-check", "failure")])
        self.assertEqual("failure", verdict.state)

    def test_unrelated_solo_pending_is_pending(self):
        verdict = reconcile.evaluate_lanes(
            green_pairs() + [lane("extra-check", None, status="in_progress")]
        )
        self.assertEqual("pending", verdict.state)

    def test_unexpected_solo_skip_is_pending(self):
        verdict = reconcile.evaluate_lanes(green_pairs() + [lane("extra-check", "skipped")])
        self.assertEqual("pending", verdict.state)

    def test_push_only_release_skips_are_intentional(self):
        lanes = green_pairs() + [
            lane("sign", "skipped"),
            lane("publish", "skipped"),
            lane("publish-container", "skipped"),
            lane("Regenerate plugin profiles", "skipped"),
        ]
        verdict = reconcile.evaluate_lanes(lanes)
        self.assertEqual("success", verdict.state, verdict.description)
        self.assertNotIn("unverified", verdict.description)

    def test_release_build_is_evaluated_when_present(self):
        skipped = reconcile.evaluate_lanes(green_pairs() + [lane("build", "skipped")])
        self.assertEqual("pending", skipped.state)
        budget = reconcile.evaluate_lanes(
            green_pairs() + [lane("build", "failure", budget=True)]
        )
        self.assertEqual("pending", budget.state)
        failed = reconcile.evaluate_lanes(green_pairs() + [lane("build", "failure")])
        self.assertEqual("failure", failed.state)
        green = reconcile.evaluate_lanes(green_pairs() + [lane("build", "success")])
        self.assertEqual("success", green.state)

    def test_path_filtered_sbob_drift_is_evaluated_when_present(self):
        name = "Profile drift check (hand-edit guard, #26)"
        self.assertEqual(
            "failure",
            reconcile.evaluate_lanes(green_pairs() + [lane(name, "failure")]).state,
        )
        self.assertEqual(
            "pending",
            reconcile.evaluate_lanes(green_pairs() + [lane(name, "failure", budget=True)]).state,
        )

    def test_description_is_capped_at_140_characters(self):
        verdict = reconcile.evaluate_lanes(green_pairs() + [lane("x" * 200, "failure")])
        self.assertLessEqual(len(verdict.description), 140)


class BudgetSignatureTests(unittest.TestCase):
    def test_exact_unclaimed_budget_signature(self):
        item = lane("build-and-test-hosted", "failure", check_run_id=10, job_id=20)
        api = budget_api([], [10])
        api.jobs[20] = api.jobs.pop(10)
        self.assertTrue(reconcile.is_budget_not_run(api, item))

    def test_near_miss_annotation_is_not_budget_evidence(self):
        item = lane("build-and-test-hosted", "failure", check_run_id=10, job_id=20)
        api = FakeApi(
            annotations={10: [{"message": reconcile.BUDGET_ANNOTATION + " extra"}]},
            jobs={20: {"steps": [], "runner_id": 0, "runner_name": ""}},
        )
        self.assertFalse(reconcile.is_budget_not_run(api, item))
        self.assertEqual([], api.get_calls)

    def test_executed_step_disproves_budget_not_run(self):
        item = lane("build-and-test-hosted", "failure", check_run_id=10, job_id=20)
        api = budget_api([], [10])
        api.jobs[20] = {"steps": [{"name": "follow"}], "runner_id": 0, "runner_name": ""}
        api.jobs.pop(10)
        self.assertFalse(reconcile.is_budget_not_run(api, item))

    def test_claimed_runner_disproves_budget_not_run(self):
        item = lane("build-and-test-hosted", "failure", check_run_id=10, job_id=20)
        api = budget_api([], [10])
        api.jobs[20] = {"steps": [], "runner_id": 42, "runner_name": "hosted"}
        api.jobs.pop(10)
        self.assertFalse(reconcile.is_budget_not_run(api, item))

    def test_local_lane_cannot_be_reclassified_as_hosted_budget(self):
        item = lane("build-and-test-z13a", "failure", check_run_id=10, job_id=20)
        api = budget_api([], [10])
        self.assertFalse(reconcile.is_budget_not_run(api, item))
        self.assertEqual([], api.paged_calls)


class ReconcileTests(unittest.TestCase):
    def test_reconcile_uses_head_sha_and_posts_single_status(self):
        runs = raw_green_pairs() + [
            raw_run("build-and-test-z13a", "failure", 100, head_sha=OTHER_SHA),
            raw_run("reconcile-hosted", "failure", 101),
        ]
        api = FakeApi(runs=runs)
        verdict = reconcile.reconcile_pr(api, 57, SHA, "https://example/pr/57")
        self.assertEqual("success", verdict.state)
        statuses = [post for post in api.posts if "/statuses/" in post[0]]
        self.assertEqual(1, len(statuses))
        path, payload = statuses[0]
        self.assertIn(SHA, path)
        self.assertEqual("all_ok", payload["context"])
        self.assertEqual("success", payload["state"])

    def test_budget_reclassification_still_requires_real_green_pair(self):
        runs = raw_green_pairs()
        hosted_id = 2
        runs[1] = raw_run("build-and-test-hosted", "failure", hosted_id)
        api = budget_api(runs, [hosted_id])
        verdict = reconcile.reconcile_pr(api, 57, SHA, "https://example/pr/57")
        self.assertEqual("success", verdict.state)

        runs[0] = raw_run("build-and-test-z13a", None, 1, status="queued")
        api = budget_api(runs, [hosted_id])
        verdict = reconcile.reconcile_pr(api, 57, SHA, "https://example/pr/57")
        self.assertEqual("pending", verdict.state)

    def test_failure_diagnosis_is_marker_deduped(self):
        runs = raw_green_pairs()
        runs[0] = raw_run("build-and-test-z13a", "failure", 1)
        api = FakeApi(
            runs=runs,
            jobs={1: {"steps": [{"name": "Run tests", "conclusion": "failure"}]}},
        )
        first = reconcile.reconcile_pr(api, 57, SHA, "https://example/pr/57")
        second = reconcile.reconcile_pr(api, 57, SHA, "https://example/pr/57")
        self.assertEqual("failure", first.state)
        self.assertEqual("failure", second.state)
        diagnoses = [
            payload["body"]
            for path, payload in api.posts
            if "/issues/57/comments" in path and "failed-step-diagnosis" in payload["body"]
        ]
        self.assertEqual(1, len(diagnoses))
        self.assertIn("Run tests", diagnoses[0])

    def test_pull_request_target_uses_head_not_merge_sha(self):
        number, head_sha, url = reconcile.pull_request_target({
            "number": 57,
            "pull_request": {
                "head": {"sha": SHA},
                "html_url": "https://example/pr/57",
            },
        })
        self.assertEqual((57, SHA, "https://example/pr/57"), (number, head_sha, url))


class SequenceWaitApi(FakeApi):
    def __init__(self, polls: list[tuple[list[dict], list[dict]]]):
        super().__init__()
        self.polls = polls
        self.poll_index = 0

    def paged(self, path: str, collection_key: str | None = None) -> list:
        index = min(self.poll_index, len(self.polls) - 1)
        runs, checks = self.polls[index]
        if "/actions/runs" in path:
            return runs
        if "/check-runs" in path:
            if self.poll_index < len(self.polls) - 1:
                self.poll_index += 1
            return checks
        raise AssertionError(path)


class WaitForBoardTests(unittest.TestCase):
    def test_waits_for_two_consecutive_settled_polls_and_excludes_own_run(self):
        own_running = [{"id": 999, "status": "in_progress"}]
        other_running = [{"id": 1000, "status": "queued"}]
        api = SequenceWaitApi([
            (own_running + other_running, []),
            (own_running, []),
            (own_running, []),
        ])
        sleeps: list[float] = []
        settled = reconcile.wait_for_board(
            api,
            SHA,
            999,
            timeout_seconds=120,
            poll_seconds=30,
            sleep=sleeps.append,
            monotonic=lambda: 0.0,
        )
        self.assertTrue(settled)
        self.assertEqual([30, 30], sleeps)

    def test_reconciler_sibling_does_not_deadlock_the_settle_wait(self):
        own_running = [{"id": 999, "status": "in_progress"}]
        sibling_running = [{
            "id": 1000,
            "status": "in_progress",
            "path": ".github/workflows/all-ok.yml",
        }]
        api = SequenceWaitApi([
            (own_running + sibling_running, []),
            (own_running + sibling_running, []),
        ])
        sleeps: list[float] = []
        settled = reconcile.wait_for_board(
            api,
            SHA,
            999,
            timeout_seconds=120,
            poll_seconds=30,
            sleep=sleeps.append,
            monotonic=lambda: 0.0,
        )
        self.assertTrue(settled)
        self.assertEqual([30], sleeps)

    def test_timeout_returns_for_honest_current_board_classification(self):
        api = SequenceWaitApi([([{"id": 1000, "status": "queued"}], [])])
        settled = reconcile.wait_for_board(
            api,
            SHA,
            999,
            timeout_seconds=0,
            poll_seconds=30,
            sleep=lambda _: self.fail("timeout must not sleep"),
            monotonic=lambda: 10.0,
        )
        self.assertFalse(settled)


class ReconcilerErrorTests(unittest.TestCase):
    def test_unexpected_error_posts_error_status_for_the_pr_head(self):
        event = {
            "number": 57,
            "pull_request": {
                "head": {"sha": SHA},
                "html_url": f"https://github.com/{REPO}/pull/57",
            },
        }
        with tempfile.TemporaryDirectory() as directory:
            event_path = Path(directory) / "event.json"
            event_path.write_text(json.dumps(event), encoding="utf-8")
            api = FakeApi()
            environment = {
                "GITHUB_REPOSITORY": REPO,
                "GH_TOKEN": "token",
                "GITHUB_EVENT_PATH": str(event_path),
                "GITHUB_EVENT_NAME": "pull_request",
                "GITHUB_RUN_ID": "999",
            }
            with (
                mock.patch.dict(os.environ, environment, clear=False),
                mock.patch.object(reconcile, "GitHubApi", return_value=api),
                mock.patch.object(
                    reconcile,
                    "wait_for_board",
                    side_effect=RuntimeError("unexpected boom"),
                ),
            ):
                result = reconcile.main()

        self.assertEqual(1, result)
        status_posts = [
            payload
            for path, payload in api.posts
            if path == f"/repos/{REPO}/statuses/{SHA}"
        ]
        self.assertEqual(1, len(status_posts))
        self.assertEqual("error", status_posts[0]["state"])
        self.assertEqual("all_ok", status_posts[0]["context"])
        self.assertIn("unexpected boom", status_posts[0]["description"])


class WorkflowContractTests(unittest.TestCase):
    def test_ci_declares_windows_race_pair(self):
        text = (ROOT / ".github/workflows/ci.yml").read_text(encoding="utf-8")
        self.assertIn("build-and-test-z13a:", text)
        self.assertIn("build-and-test-hosted:", text)
        self.assertIn("runs-on: [self-hosted, z13-a]", text)
        self.assertIn("runs-on: windows-latest", text)
        self.assertNotIn("build-and-test-z13a-linux", text)

    def test_codeql_declares_two_explicit_race_pairs_without_matrix(self):
        text = (ROOT / ".github/workflows/codeql.yml").read_text(encoding="utf-8")
        for name in (
            "codeql-actions-z13a-linux",
            "codeql-actions-hosted",
            "codeql-csharp-z13a-linux",
            "codeql-csharp-hosted",
        ):
            self.assertIn(name + ":", text)
        self.assertNotIn("matrix:", text)
        self.assertNotIn("Analyze (${{", text)

    def test_all_ok_uses_shared_script_and_edited_retrigger(self):
        text = (ROOT / ".github/workflows/all-ok.yml").read_text(encoding="utf-8")
        self.assertIn("edited", text)
        self.assertIn(".github/scripts/reconcile_all_ok.py", text)
        self.assertIn("reconcile-z13a-linux:", text)
        self.assertIn("reconcile-hosted:", text)


if __name__ == "__main__":
    unittest.main()
