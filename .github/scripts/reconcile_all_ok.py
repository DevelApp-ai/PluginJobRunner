#!/usr/bin/env python3
"""Write PluginJobRunner's single, fail-closed all_ok commit status.

Three race pairs are required on every PR: Windows build/test, CodeQL Actions,
and CodeQL C#. One genuinely green lane carries its pair. Missing or skipped
required evidence is pending, never green. Other checks that appear are also
evaluated, except the reconciler itself and explicitly push-only release jobs.

Only the exact GitHub Actions budget annotation, zero executed job steps, and
proof that no runner claimed the hosted job classify a failure as
infrastructure not-run. That state is pending unless a real green sibling
carries the pair. Every other failure remains red.
"""

from __future__ import annotations

import json
import os
import re
import subprocess
import sys
import time
from dataclasses import dataclass, replace
from typing import Any, Callable
from urllib.parse import urlencode

BUDGET_ANNOTATION = (
    "The job was not started because an Actions budget is preventing further use."
)
FAILURE_CONCLUSIONS = {
    "failure",
    "cancelled",
    "timed_out",
    "action_required",
    "startup_failure",
}
PAIR_SPECS = (
    ("build-and-test", "build-and-test-z13a", "build-and-test-hosted"),
    ("codeql-actions", "codeql-actions-z13a-linux", "codeql-actions-hosted"),
    ("codeql-csharp", "codeql-csharp-z13a-linux", "codeql-csharp-hosted"),
    ("all-ok", "all_ok", "all_ok-hosted"),
)
HOSTED_LANES = {hosted for _, _, hosted in PAIR_SPECS} | {
    # release.yml build and the path-filtered SBoB PR drift check are solo
    # hosted lanes. They are required when present, but absent when their
    # workflow does not apply to the changed paths.
    "build",
    "Profile drift check (hand-edit guard, #26)",
}
PAIR_LANES = {name for _, local, hosted in PAIR_SPECS for name in (local, hosted)}
INTENTIONAL_SKIP_NAMES = {
    # release.yml jobs that are push-only and therefore intentionally skipped
    # on pull requests. The release build itself is not in this set.
    "sign",
    "publish",
    "publish-container",
    # sbob-regenerate.yml runs regeneration outside pull_request events.
    "Regenerate plugin profiles",
}
JOB_URL_PATTERN = re.compile(r"/actions/runs/\d+/job/(\d+)(?:\D|$)")


class ApiError(RuntimeError):
    """A GitHub API response was unavailable or malformed."""


class GitHubApi:
    """Small curl transport; no gh, jq, or third-party Python package needed."""

    def __init__(
        self,
        repo: str,
        token: str,
        api_url: str = "https://api.github.com",
        runner: Any = subprocess.run,
    ) -> None:
        self.repo = repo
        self.token = token
        self.api_url = api_url.rstrip("/")
        self.runner = runner

    def request(self, method: str, path: str, payload: dict[str, Any] | None = None) -> Any:
        url = path if path.startswith("https://") else f"{self.api_url}{path}"
        command = [
            "curl",
            "-sS",
            "-X",
            method,
            "-H",
            f"Authorization: Bearer {self.token}",
            "-H",
            "Accept: application/vnd.github+json",
            "-H",
            "X-GitHub-Api-Version: 2022-11-28",
        ]
        if payload is not None:
            command.extend(
                ["-H", "Content-Type: application/json", "--data", json.dumps(payload)]
            )
        command.extend(["-w", "\\n%{http_code}", url])
        try:
            completed = self.runner(
                command,
                capture_output=True,
                text=True,
                timeout=30,
                check=False,
            )
        except (OSError, subprocess.TimeoutExpired) as exc:
            raise ApiError(f"{method} {path} could not run curl: {exc}") from exc

        body, separator, code_text = completed.stdout.rpartition("\n")
        if not separator:
            detail = completed.stderr.strip()[:400] or "missing HTTP status"
            raise ApiError(f"{method} {path} returned no HTTP status: {detail}")
        try:
            status_code = int(code_text.strip())
        except ValueError as exc:
            raise ApiError(f"{method} {path} returned invalid HTTP status {code_text!r}") from exc
        if completed.returncode != 0 or not 200 <= status_code < 300:
            detail = body.strip()[:400] or completed.stderr.strip()[:400]
            raise ApiError(f"{method} {path} -> HTTP {status_code}: {detail}")
        if not body.strip():
            return None
        try:
            return json.loads(body)
        except json.JSONDecodeError as exc:
            raise ApiError(f"{method} {path} returned malformed JSON: {exc}") from exc

    def get(self, path: str) -> Any:
        return self.request("GET", path)

    def post(self, path: str, payload: dict[str, Any]) -> Any:
        return self.request("POST", path, payload)

    def paged(self, path: str, collection_key: str | None = None) -> list[Any]:
        items: list[Any] = []
        page = 1
        while True:
            query = urlencode({"per_page": 100, "page": page})
            separator = "&" if "?" in path else "?"
            data = self.get(f"{path}{separator}{query}")
            if collection_key is None:
                batch = data
            elif isinstance(data, dict):
                batch = data.get(collection_key)
            else:
                batch = None
            if not isinstance(batch, list):
                raise ApiError(f"GET {path} page {page} returned an invalid collection")
            items.extend(batch)
            if len(batch) < 100:
                return items
            page += 1


@dataclass(frozen=True)
class Lane:
    name: str
    status: str
    conclusion: str | None
    check_run_id: int
    job_id: int | None
    budget_not_run: bool = False

    @property
    def success(self) -> bool:
        return self.status == "completed" and self.conclusion == "success"

    @property
    def pending(self) -> bool:
        return self.status != "completed" or self.conclusion is None

    @property
    def skipped(self) -> bool:
        return self.status == "completed" and self.conclusion == "skipped"

    @property
    def real_failure(self) -> bool:
        return (
            self.status == "completed"
            and self.conclusion in FAILURE_CONCLUSIONS
            and not self.budget_not_run
        )


@dataclass(frozen=True)
class Verdict:
    state: str
    description: str


def lane_from_check_run(raw: dict[str, Any]) -> Lane:
    name = raw.get("name")
    status = raw.get("status")
    check_run_id = raw.get("id")
    if (
        not isinstance(name, str)
        or not isinstance(status, str)
        or type(check_run_id) is not int
        or check_run_id <= 0
    ):
        raise ApiError("A check run is missing its name, status, or positive integer id")
    conclusion = raw.get("conclusion")
    if conclusion is not None and not isinstance(conclusion, str):
        raise ApiError(f"Check run {name} has an invalid conclusion")
    details_url = raw.get("details_url") or raw.get("html_url") or ""
    match = JOB_URL_PATTERN.search(details_url) if isinstance(details_url, str) else None
    job_id = int(match.group(1)) if match else None
    return Lane(name, status, conclusion, check_run_id, job_id)


def is_ignored_check_name(name: str) -> bool:
    """Ignore only the status writer lanes and the retired budget gate.

    The all_ok local gate is NOT ignored: it is the local lane of the all-ok
    race pair (all_ok / all_ok-hosted), so a red gate fails the verdict and
    a green gate carries the pair while the hosted twin stands down
    (skipped) pre-merge.
    """
    return (
        name.startswith(("all_ok ", "all_ok(", "all_ok:"))
        or name.startswith("reconcile-")
        or name == "hosted-fallback-armed"
    )


def has_exact_budget_annotation(api: GitHubApi, check_run_id: int) -> bool:
    annotations = api.paged(f"/repos/{api.repo}/check-runs/{check_run_id}/annotations")
    return any(
        isinstance(annotation, dict) and annotation.get("message") == BUDGET_ANNOTATION
        for annotation in annotations
    )


def is_budget_not_run(api: GitHubApi, lane: Lane) -> bool:
    """Return true only for the complete, exact unclaimed-hosted-job signature."""
    if (
        lane.name not in HOSTED_LANES
        or lane.status != "completed"
        or lane.conclusion != "failure"
        or lane.job_id is None
    ):
        return False
    if not has_exact_budget_annotation(api, lane.check_run_id):
        return False

    job = api.get(f"/repos/{api.repo}/actions/jobs/{lane.job_id}")
    if not isinstance(job, dict):
        raise ApiError(f"Job {lane.job_id} returned a non-object response")
    required_fields = {"steps", "runner_id", "runner_name"}
    if not required_fields.issubset(job):
        return False
    steps = job["steps"]
    runner_id = job["runner_id"]
    no_runner_id = runner_id is None or (type(runner_id) is int and runner_id == 0)
    no_runner = no_runner_id and job["runner_name"] in (None, "")
    return isinstance(steps, list) and not steps and no_runner


def _cap_description(text: str) -> str:
    return text if len(text) <= 140 else text[:137] + "..."


def _pair_verdict(
    pair_name: str,
    local_name: str,
    hosted_name: str,
    by_name: dict[str, Lane],
) -> Verdict:
    lanes = [by_name.get(local_name), by_name.get(hosted_name)]
    present = [lane for lane in lanes if lane is not None]

    # A required pair never becomes inert merely because it is absent or
    # skipped. One real green lane is sufficient to carry the race pair.
    carrying = [lane.name for lane in present if lane.success]
    if carrying:
        return Verdict("success", f"{pair_name}={','.join(carrying)}")

    failures = [lane.name for lane in present if lane.real_failure]
    if failures:
        return Verdict("failure", f"{pair_name} failure: {','.join(failures)}")

    reasons: list[str] = []
    for lane, expected_name in zip(lanes, (local_name, hosted_name)):
        if lane is None:
            reasons.append(f"{expected_name}=missing")
        elif lane.budget_not_run:
            reasons.append(f"{lane.name}=budget-not-run")
        elif lane.pending:
            reasons.append(f"{lane.name}={lane.status}")
        else:
            reasons.append(f"{lane.name}={lane.conclusion or 'no-conclusion'}")
    return Verdict("pending", f"{pair_name} unverified ({'; '.join(reasons)})")


def evaluate_lanes(lanes: list[Lane]) -> Verdict:
    """Pure verdict function, kept separate for the hostile-case test matrix."""
    if not lanes:
        return Verdict("pending", "no check evidence; all required pairs are missing")

    by_name: dict[str, Lane] = {}
    duplicates: list[str] = []
    for lane in lanes:
        if is_ignored_check_name(lane.name):
            continue
        if lane.name in by_name:
            duplicates.append(lane.name)
        else:
            by_name[lane.name] = lane
    if duplicates:
        names = ",".join(sorted(set(duplicates)))
        return Verdict("failure", _cap_description(f"duplicate check name(s): {names}"))
    if not by_name:
        return Verdict("pending", "no required check evidence")

    pairs = [
        _pair_verdict(pair_name, local, hosted, by_name)
        for pair_name, local, hosted in PAIR_SPECS
    ]
    solo: list[Verdict] = []
    for name, lane in sorted(by_name.items()):
        if name in PAIR_LANES:
            continue
        if lane.success:
            solo.append(Verdict("success", f"{name}=success"))
        elif lane.real_failure:
            solo.append(Verdict("failure", f"{name} failure: {lane.conclusion}"))
        elif lane.budget_not_run:
            solo.append(Verdict("pending", f"{name} unverified (budget-not-run)"))
        elif lane.pending:
            solo.append(Verdict("pending", f"{name} unverified ({lane.status})"))
        elif lane.skipped and name in INTENTIONAL_SKIP_NAMES:
            solo.append(Verdict("inert", f"{name}=intentional-skip"))
        else:
            solo.append(
                Verdict("pending", f"{name} unverified ({lane.conclusion or 'no-conclusion'})")
            )

    results = pairs + solo
    failures = [result.description for result in results if result.state == "failure"]
    pending = [result.description for result in results if result.state == "pending"]
    if failures:
        return Verdict("failure", _cap_description("failed: " + "; ".join(failures)))
    if pending:
        return Verdict("pending", _cap_description("unverified: " + "; ".join(pending)))

    green = [result.description for result in results if result.state == "success"]
    if not green:
        return Verdict("pending", "no real green required evidence")
    inert_count = sum(result.state == "inert" for result in results)
    description = "green: " + "; ".join(green)
    if inert_count:
        description += f"; {inert_count} intentional skip(s)"
    return Verdict("success", _cap_description(description))


def _post_failure_diagnosis(
    api: GitHubApi,
    pr_number: int,
    head_sha: str,
    lanes: list[Lane],
) -> None:
    """Post one marker-deduped comment naming the failed steps for a red head."""
    failures = [lane for lane in lanes if lane.real_failure and lane.job_id is not None]
    if not failures:
        return
    marker = f"failed-step-diagnosis:{head_sha}"
    comments = api.paged(f"/repos/{api.repo}/issues/{pr_number}/comments")
    if any(isinstance(comment, dict) and marker in str(comment.get("body", "")) for comment in comments):
        return

    lines = [f"**all_ok failed-step diagnosis** (head {head_sha})"]
    for lane in failures:
        job = api.get(f"/repos/{api.repo}/actions/jobs/{lane.job_id}")
        steps = job.get("steps") if isinstance(job, dict) else None
        names: list[str] = []
        if isinstance(steps, list):
            names = [
                str(step.get("name"))
                for step in steps
                if isinstance(step, dict) and step.get("conclusion") in FAILURE_CONCLUSIONS
            ]
        lines.append(f"- {lane.name}: {', '.join(names) if names else 'job-level failure'}")
    lines.extend(["", marker])
    api.post(
        f"/repos/{api.repo}/issues/{pr_number}/comments",
        {"body": "\n".join(lines)[:6000]},
    )


def reconcile_pr(api: GitHubApi, pr_number: int, head_sha: str, pr_url: str) -> Verdict:
    raw_runs = api.paged(f"/repos/{api.repo}/commits/{head_sha}/check-runs", "check_runs")
    lanes: list[Lane] = []
    for raw in raw_runs:
        if not isinstance(raw, dict):
            raise ApiError("A check-run entry is not an object")
        raw_head_sha = raw.get("head_sha")
        if not isinstance(raw_head_sha, str) or not raw_head_sha:
            raise ApiError("A check run is missing its head_sha")
        if raw_head_sha != head_sha:
            continue
        lane = lane_from_check_run(raw)
        if is_ignored_check_name(lane.name):
            continue
        if is_budget_not_run(api, lane):
            lane = replace(lane, budget_not_run=True)
        lanes.append(lane)

    verdict = evaluate_lanes(lanes)
    api.post(
        f"/repos/{api.repo}/statuses/{head_sha}",
        {
            "state": verdict.state,
            "context": "all_ok",
            "description": _cap_description(verdict.description),
            "target_url": pr_url,
        },
    )
    print(f"PR #{pr_number} ({head_sha}): all_ok={verdict.state} - {verdict.description}")
    if verdict.state == "failure":
        try:
            _post_failure_diagnosis(api, pr_number, head_sha, lanes)
        except Exception as exc:
            # The red status is already durable. Diagnosis must not turn a
            # correctly classified red head into a reconciler transport error.
            print(f"failed-step diagnosis unavailable: {exc}", file=sys.stderr)
    return verdict


def pull_request_target(event: dict[str, Any]) -> tuple[int, str, str]:
    """Use the PR head, never GITHUB_SHA (a synthetic merge commit on PR events)."""
    pull_request = event.get("pull_request")
    if not isinstance(pull_request, dict):
        raise ApiError("The pull_request event has no pull_request object")
    number = event.get("number") or pull_request.get("number")
    head = pull_request.get("head")
    head_sha = head.get("sha") if isinstance(head, dict) else None
    if not isinstance(number, int) or not isinstance(head_sha, str):
        raise ApiError("The pull_request event has no integer number or head.sha")
    html_url = pull_request.get("html_url")
    return number, head_sha, html_url if isinstance(html_url, str) else ""


def wait_for_board(
    api: GitHubApi,
    head_sha: str,
    current_run_id: int,
    timeout_seconds: int = 1500,
    poll_seconds: int = 30,
    sleep: Callable[[float], None] = time.sleep,
    monotonic: Callable[[], float] = time.monotonic,
) -> bool:
    """Wait for other runs/checks to settle before writing the PR verdict.

    Actions-created check runs do not reliably emit check_run events. Two
    consecutive settled polls avoid writing an early pending status. Timeout
    still returns so the caller can classify the current board honestly.
    """
    deadline = monotonic() + max(0, timeout_seconds)
    settled_once = False
    while True:
        runs = api.paged(
            f"/repos/{api.repo}/actions/runs?head_sha={head_sha}",
            "workflow_runs",
        )
        running_runs = 0
        for run in runs:
            if not isinstance(run, dict):
                raise ApiError("A workflow-run entry is not an object")
            run_id = run.get("id")
            status = run.get("status")
            if type(run_id) is not int or not isinstance(status, str):
                raise ApiError("A workflow run is missing its integer id or status")
            if run_id != current_run_id and status != "completed":
                # The local and hosted reconcilers must not wait for each
                # other. Exclude the whole all-ok workflow, not only this run.
                if run.get("path") == ".github/workflows/all-ok.yml":
                    continue
                running_runs += 1

        raw_checks = api.paged(
            f"/repos/{api.repo}/commits/{head_sha}/check-runs",
            "check_runs",
        )
        running_checks = 0
        for raw in raw_checks:
            if not isinstance(raw, dict) or raw.get("head_sha") != head_sha:
                continue
            lane = lane_from_check_run(raw)
            if not is_ignored_check_name(lane.name) and lane.status != "completed":
                running_checks += 1

        running = running_runs + running_checks
        print(f"all_ok settle poll: {running} run/check(s) not completed")
        if running == 0:
            if settled_once:
                return True
            settled_once = True
        else:
            settled_once = False

        if monotonic() >= deadline:
            return False
        sleep(max(0, poll_seconds))


def _post_error_comment(api: GitHubApi, pr_number: int | None, message: str) -> None:
    if pr_number is None:
        return
    try:
        api.post(
            f"/repos/{api.repo}/issues/{pr_number}/comments",
            {"body": f"**all_ok reconciler error**\n\n{message[:1500]}"},
        )
    except Exception:
        # The original API error is more important than a secondary comment failure.
        pass


def main() -> int:
    repo = os.environ.get("GITHUB_REPOSITORY", "")
    token = os.environ.get("GH_TOKEN") or os.environ.get("GITHUB_TOKEN") or ""
    event_path = os.environ.get("GITHUB_EVENT_PATH", "")
    event_name = os.environ.get("GITHUB_EVENT_NAME", "")
    current_pr: int | None = None
    current_head_sha: str | None = None
    current_pr_url = ""
    api: GitHubApi | None = None
    try:
        if not repo or not token or not event_path:
            raise ApiError("GITHUB_REPOSITORY, GH_TOKEN, and GITHUB_EVENT_PATH are required")
        with open(event_path, "r", encoding="utf-8") as handle:
            event = json.load(handle)
        if not isinstance(event, dict):
            raise ApiError("The event payload is not a JSON object")
        api = GitHubApi(
            repo,
            token,
            os.environ.get("GITHUB_API_URL", "https://api.github.com"),
        )

        if event_name == "pull_request":
            current_pr, current_head_sha, current_pr_url = pull_request_target(event)
            try:
                current_run_id = int(os.environ.get("GITHUB_RUN_ID", "0"))
                wait_seconds = int(os.environ.get("ALL_OK_WAIT_SECONDS", "1500"))
                poll_seconds = int(os.environ.get("ALL_OK_POLL_SECONDS", "30"))
            except ValueError as exc:
                raise ApiError("ALL_OK wait/poll settings and GITHUB_RUN_ID must be integers") from exc
            settled = wait_for_board(
                api,
                current_head_sha,
                current_run_id,
                timeout_seconds=wait_seconds,
                poll_seconds=poll_seconds,
            )
            if not settled:
                print("all_ok settle window elapsed; classifying the current board")
            reconcile_pr(api, current_pr, current_head_sha, current_pr_url)
            return 0

        pull_requests = api.paged(f"/repos/{repo}/pulls?state=open")
        for pull_request in pull_requests:
            if not isinstance(pull_request, dict) or not isinstance(pull_request.get("number"), int):
                continue
            current_pr = pull_request["number"]
            head = pull_request.get("head")
            current_head_sha = head.get("sha") if isinstance(head, dict) else None
            if not isinstance(current_head_sha, str):
                detail = api.get(f"/repos/{repo}/pulls/{current_pr}")
                head = detail.get("head") if isinstance(detail, dict) else None
                current_head_sha = head.get("sha") if isinstance(head, dict) else None
            if not isinstance(current_head_sha, str):
                raise ApiError(f"PR #{current_pr} has no head.sha")
            current_pr_url = f"https://github.com/{repo}/pull/{current_pr}"
            reconcile_pr(api, current_pr, current_head_sha, current_pr_url)
        return 0
    except Exception as exc:
        # Any reconciler failure must produce an error status when the head is
        # known. Unexpected programming errors must not bypass that fail-closed
        # path merely because they are not ApiError or ValueError subclasses.
        message = str(exc)
        print(f"::error::all_ok reconciler: {message}", file=sys.stderr)
        if api is not None:
            _post_error_comment(api, current_pr, message)
            if current_head_sha is not None:
                try:
                    api.post(
                        f"/repos/{api.repo}/statuses/{current_head_sha}",
                        {
                            "state": "error",
                            "context": "all_ok",
                            "description": _cap_description("reconciler error: " + message),
                            "target_url": current_pr_url,
                        },
                    )
                except Exception:
                    pass
        return 1


if __name__ == "__main__":
    raise SystemExit(main())
