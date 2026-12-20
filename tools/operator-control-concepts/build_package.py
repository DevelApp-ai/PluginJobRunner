"""Build the PluginJobRunner operator-concept package with base64 delivery.

Only Python's standard library is required. The output is a review candidate,
not a claim of official library execution or successful Penpot import.
"""
from __future__ import annotations

import hashlib
import html
import json
import re
import shutil
import sys
import textwrap
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
from penpot_native import (BOARD_HEIGHT, BOARD_WIDTH, Scene, Validator, export_penpot,
                           render_svg, stable_id, validate_scene)
from audit_package import run_all_audits

REPO_MODE = HERE.parent.name == "tools" and HERE.name == "operator-control-concepts"
DIST = HERE.parent.parent / "docs" / "operator-control-concepts" if REPO_MODE else HERE.parent / "dist"
NATIVE_NAME = "pluginjobrunner-operator-control-concepts.penpot"
PACK_NAME = "pluginjobrunner-operator-control-concepts-pack.zip"
README_NAME = "pluginjobrunner-operator-control-concepts-README.md"
BASELINE = "29e528f1f478563f1fb2d212ca164005065ab94b"
FILE_ID = stable_id("file", "PluginJobRunner operator concepts regenerated 2026-12-19")
FILE_NAME = "PluginJobRunner operator control concepts"
GENERATED_BY = "vibe-scene-builder/0.4.0; format-reference=penpot-library/1.3.0; repo=PluginJobRunner@29e528f; regenerated=2026-12-19; delivery=base64-pr"

BG = "#0B0F14"
PANEL = "#111C26"
PANEL2 = "#162330"
BORDER = "#294152"
TEXT = "#E6EDF3"
MUTED = "#93A8B8"
CYAN = "#39D0D8"
BLUE = "#6CA8FF"
GREEN = "#4AD7A0"
AMBER = "#F6C85F"
RED = "#FF7B8A"
PURPLE = "#C49AFF"


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def txt(scene: Scene, name: str, x: float, y: float, w: float, value: str, size: float = 14,
        color: str = TEXT, weight: int = 400, h: float | None = None, align: str = "left",
        lh: float = 1.25, max_lines: int | None = None) -> str:
    lines: list[str] = []
    wrap_at = max(1, int(w / max(1, size * 0.54)))
    for paragraph in value.split("\n"):
        if not paragraph:
            lines.append("")
        else:
            lines.extend(textwrap.wrap(paragraph, width=wrap_at, break_long_words=True,
                                       break_on_hyphens=False, replace_whitespace=False) or [""])
    if max_lines is not None and len(lines) > max_lines:
        lines = lines[:max_lines]
        lines[-1] = lines[-1][:-1] + "…" if lines[-1] else "…"
    value = "\n".join(lines)
    if h is None:
        h = max(18, len(lines) * size * lh + 4)
    return scene.text(name, x, y, w, h, value, size=size, color=color, weight=weight,
                      align=align, line_height=lh)


def badge(scene: Scene, name: str, x: float, y: float, label: str, color: str,
          w: float | None = None, text_color: str = BG) -> None:
    w = w or max(76, len(label) * 7.2 + 24)
    scene.rect(name + " background", x, y, w, 26, color, radius=6)
    txt(scene, name + " label", x + 8, y + 5, w - 16, label, size=10.5,
        color=text_color, weight=700, h=17, align="center", lh=1.1)


def button(scene: Scene, name: str, x: float, y: float, w: float, label: str,
           color: str = PANEL2, border: str = BORDER, text_color: str = TEXT, enabled: bool = False) -> None:
    scene.rect(name + " background", x, y, w, 34, color, border=border, radius=6)
    txt(scene, name + " label", x + 8, y + 8, w - 16, label, size=11.5,
        color=text_color if enabled else MUTED, weight=700, h=19, align="center", lh=1.1)
    if not enabled:
        txt(scene, name + " proposed marker", x + w - 62, y - 15, 62, "PROPOSED", size=8.5,
            color=AMBER, weight=700, h=13, align="right", lh=1.0)


def panel(scene: Scene, name: str, x: float, y: float, w: float, h: float,
          title: str | None = None, accent: str = BORDER, fill_color: str = PANEL) -> None:
    scene.rect(name + " frame", x, y, w, h, fill_color, border=accent, radius=10)
    if title:
        txt(scene, name + " title", x + 18, y + 15, w - 36, title, size=15,
            color=TEXT, weight=700, h=25)


def header(scene: Scene, title: str, subtitle: str, number: str) -> None:
    scene.rect("Top accent", 0, 0, BOARD_WIDTH, 6, CYAN)
    txt(scene, "Brand", 48, 25, 600, "PJR  /  OPERATOR CONTROL CONCEPTS", size=11,
        color=CYAN, weight=700, h=18)
    txt(scene, "Page number", 1280, 25, 112, number, size=11, color=MUTED,
        weight=700, h=18, align="right")
    txt(scene, "Page title", 48, 53, 1030, title, size=28, color=TEXT, weight=700, h=40)
    txt(scene, "Page subtitle", 48, 99, 1050, subtitle, size=12, color=MUTED, h=22)
    badge(scene, "Current badge", 1160, 53, "CURRENT", GREEN, w=232)
    badge(scene, "Proposed badge", 1160, 85, "PROPOSED", AMBER, w=232)
    badge(scene, "Example badge", 1160, 117, "EXAMPLE DATA", PURPLE, w=232, text_color=BG)


def footer(scene: Scene, note: str = "Editable concept layers • generated SVG preview, not a Penpot screenshot • see README for sources and limits") -> None:
    scene.line("Footer rule", 48, 970, 1344, BORDER, height=1)
    txt(scene, "Footer note", 48, 982, 1344, note, size=10.5, color=MUTED, h=20)


def table(scene: Scene, name: str, x: float, y: float, widths: list[float], headers: list[str],
          rows: list[list[str]], row_h: float = 58, header_h: float = 34, font_size: float = 10.5) -> float:
    total_w = sum(widths)
    total_h = header_h + row_h * len(rows)
    scene.rect(name + " outer", x, y, total_w, total_h, PANEL2, border=BORDER, radius=6)
    scene.rect(name + " header background", x, y, total_w, header_h, BORDER, radius=6)
    xx = x
    for i, (w, value) in enumerate(zip(widths, headers)):
        if i:
            scene.rect(f"{name} header divider {i}", xx, y, 1, total_h, BORDER)
        txt(scene, f"{name} header {i}", xx + 10, y + 9, w - 20, value, size=font_size,
            color=TEXT, weight=700, h=19, max_lines=1)
        xx += w
    for r, row in enumerate(rows):
        yy = y + header_h + r * row_h
        if r % 2:
            scene.rect(f"{name} row shade {r}", x + 1, yy, total_w - 2, row_h, "#13202B")
        scene.line(f"{name} row rule {r}", x, yy, total_w, BORDER, height=1)
        xx = x
        for c, (w, value) in enumerate(zip(widths, row)):
            if c:
                scene.rect(f"{name} cell divider {r}-{c}", xx, yy, 1, row_h, BORDER)
            txt(scene, f"{name} cell {r}-{c}", xx + 10, yy + 8, w - 20, value,
                size=font_size, color=TEXT if c == 0 else MUTED, h=row_h - 14,
                lh=1.15, max_lines=2)
            xx += w
    return total_h


def bullet_list(scene: Scene, name: str, x: float, y: float, w: float, items: list[str],
                size: float = 12, gap: float = 12, color: str = MUTED, bullet_color: str = CYAN) -> float:
    yy = y
    for i, item in enumerate(items):
        scene.circle(f"{name} bullet {i}", x, yy + 6, 7, 7, bullet_color)
        txt(scene, f"{name} item {i}", x + 18, yy, w - 18, item, size=size, color=color, lh=1.25)
        lines = max(1, len(textwrap.wrap(item, width=max(1, int((w-18)/(size*0.54))))))
        yy += max(28, lines * size * 1.25 + gap)
    return yy


def new_scene(key: str, name: str) -> Scene:
    return Scene(FILE_ID, key, name, BG)


def scene_comparison() -> Scene:
    s = new_scene("00", "00 Comparison + evidence model")
    header(s, "Choose the evidence before the interface", "PluginJobRunner itself • reviewed baseline 29e528f • alternatives are intended to be mixed", "00 / 06")
    panel(s, "Evidence panel", 48, 162, 840, 366, "Evidence model: keep the sources distinct", accent=CYAN)
    evidence = [
        ("JOB LEDGER", "PostgreSQL Job rows, status and correlation metadata", GREEN),
        ("QUARTZ", "Registered schedules and next-fire calculations", BLUE),
        ("HEALTH", "Live, ready and aggregate bodies, not HTTP status alone", AMBER),
        ("KUBERNETES", "Workload/fire identity, polling and terminal evidence", PURPLE),
    ]
    for i, (label, body, color) in enumerate(evidence):
        yy = 224 + i * 70
        badge(s, f"Evidence {i}", 72, yy, label, color, w=150)
        txt(s, f"Evidence body {i}", 242, yy + 1, 614, body, size=12.5, color=TEXT, h=44)
    panel(s, "Composition panel", 912, 162, 480, 366, "Recommended composition", accent=GREEN)
    bullet_list(s, "Composition list", 936, 224, 432, [
        "A provides the operator shell and exception queue.",
        "B supplies correlation and raw evidence detail.",
        "C explains next fire; editing stays disabled.",
        "D reconciles in-process and Kubernetes lifecycles.",
        "E separates plugin administration from operations.",
        "Page 06 supplies action safety everywhere.",
    ], size=11.5, gap=7)
    panel(s, "Decision panel", 48, 552, 1344, 394, "Decision matrix: what is known versus what needs a contract", accent=BORDER)
    table(s, "Decision table", 72, 614, [260, 370, 370, 296],
          ["Surface", "CURRENT evidence", "PROPOSED interaction", "Reuse"],
          [
              ["Jobs", "Rows and execution messages", "Filter, inspect, correlate", "B detail"],
              ["Schedules", "Quartz registrations", "Explain next fire", "C read-only"],
              ["Execution", "Inline and K8s paths differ", "Reconciliation drawer", "D topology"],
              ["Plugins", "Validation and loader health", "Admin catalog and reset", "E catalog"],
          ], row_h=54, header_h=34, font_size=10.5)
    txt(s, "Decision footnote", 72, 886, 1280, "No pause, resume, abort, retry or schedule-management API is assumed to exist. Proposed controls remain visibly disabled until contracts are verified.", size=11.5, color=AMBER, h=38)
    footer(s)
    return s


def scene_cockpit() -> Scene:
    s = new_scene("01", "01 A Operator cockpit")
    header(s, "A  Operator cockpit", "A shell for exceptions and selected-job context • all displayed runs are EXAMPLE DATA", "01 / 06")
    health = [
        ("LIVE", "Quartz + plugin loader", "Degraded body can still be HTTP 200", AMBER),
        ("READY", "PostgreSQL", "Readiness is a separate signal", GREEN),
        ("AGGREGATE", "/health", "Inspect both body and status", BLUE),
    ]
    for i, (label, body, note, color) in enumerate(health):
        x = 48 + i * 448
        panel(s, f"Health {i}", x, 162, 416, 128, None, accent=color)
        badge(s, f"Health badge {i}", x + 18, 180, label, color, w=132)
        txt(s, f"Health body {i}", x + 18, 218, 380, body, size=14, color=TEXT, weight=700, h=24)
        txt(s, f"Health note {i}", x + 18, 248, 380, note, size=11, color=MUTED, h=28)
    panel(s, "Exception panel", 48, 314, 848, 400, "Exception queue • EXAMPLE DATA", accent=RED)
    table(s, "Exception table", 72, 376, [142, 176, 156, 326],
          ["Job", "Correlation", "State", "Evidence"], [
              ["job_1042", "corr_7f3a", "Failed=3", "plugin rejected; see raw message"],
              ["job_1041", "corr_91bc", "Running=1", "K8s poll pending; not a failure"],
              ["job_1039", "corr_22ad", "Pending=0", "inline execute requested"],
              ["job_1038", "corr_08ef", "Success=2", "duration not maintained on reviewed path"],
          ], row_h=52, header_h=34, font_size=10.2)
    txt(s, "Exception note", 72, 674, 792, "The queue is a proposed view over evidence. It does not imply a durable execute-async queue or automatic status transitions.", size=11, color=AMBER, h=30)
    panel(s, "Selected panel", 920, 314, 472, 400, "Selected job summary", accent=CYAN)
    txt(s, "Selected id", 944, 376, 424, "job_1042  /  Failed=3", size=18, color=TEXT, weight=700, h=30)
    bullet_list(s, "Selected facts", 944, 420, 424, [
        "CorrelationId: corr_7f3a", "EmittedBy: example-host",
        "TriggerId: nightly-batch", "JobExecutionMessage: raw evidence first",
    ], size=11.5, gap=8)
    button(s, "Retry button", 944, 606, 190, "Retry", enabled=False)
    button(s, "Abort button", 1150, 606, 190, "Abort", enabled=False)
    txt(s, "Selected safety", 944, 656, 424, "Actions require verified API semantics, idempotency and confirmation.", size=11, color=AMBER, h=34)
    panel(s, "Cockpit rule panel", 48, 738, 1344, 188, "Operator rule", accent=AMBER)
    txt(s, "Cockpit rule text", 72, 800, 1280, "Show health body details, preserve correlation identity and keep DELETE row removal separate from cancellation. A green HTTP response is not enough to declare the system healthy.", size=14, color=TEXT, h=52)
    footer(s)
    return s


def scene_ledger() -> Scene:
    s = new_scene("02", "02 B Job ledger + evidence detail")
    header(s, "B  Job ledger + evidence detail", "Correlation and raw JobExecutionMessage before action buttons • statuses are stored numeric values", "02 / 06")
    panel(s, "Filter panel", 48, 162, 1344, 82, None, accent=BORDER)
    txt(s, "Filter label", 72, 184, 160, "FILTER / SEARCH", size=11, color=CYAN, weight=700, h=20)
    for i, (label, w) in enumerate([("All statuses", 150), ("CorrelationId", 170), ("EmittedBy", 150), ("TriggerId", 150)]):
        button(s, f"Filter {i}", 250 + i * 180, 184, w, label, enabled=True)
    txt(s, "Filter example", 1000, 187, 360, "EXAMPLE DATA • not a live query", size=11, color=PURPLE, h=20, align="right")
    panel(s, "Ledger panel", 48, 268, 1344, 294, "Job ledger • EXAMPLE DATA", accent=BLUE)
    table(s, "Ledger table", 72, 330, [150, 190, 130, 180, 220, 236],
          ["JobId", "CorrelationId", "Status", "EmittedBy", "TriggerId", "NextFireAtUtc"], [
              ["job_1042", "corr_7f3a", "3 Failed", "example-host", "nightly-batch", "2026-12-19 02:00Z"],
              ["job_1041", "corr_91bc", "1 Running", "example-host", "hourly-sync", "2026-12-19 03:00Z"],
              ["job_1039", "corr_22ad", "0 Pending", "api-example", "manual", "n/a"],
              ["job_1038", "corr_08ef", "2 Success", "quartz-example", "five-second-debug", "2026-12-19 03:05Z"],
          ], row_h=43, header_h=32, font_size=9.8)
    panel(s, "Detail panel", 48, 586, 840, 340, "Evidence detail", accent=CYAN)
    fields = [
        ("CorrelationId", "corr_7f3a"), ("EmittedBy", "example-host"),
        ("TriggerId", "nightly-batch"), ("TriggerExpression", "0 0 2 * * ?"),
        ("NextFireAtUtc", "2026-12-19 02:00Z"), ("LastOutcomeAtUtc", "2026-12-19 01:00Z"),
    ]
    for i, (label, value) in enumerate(fields):
        xx = 72 + (i % 2) * 400
        yy = 648 + (i // 2) * 60
        txt(s, f"Field label {i}", xx, yy, 370, label, size=10.5, color=CYAN, weight=700, h=18)
        txt(s, f"Field value {i}", xx, yy + 21, 370, value, size=12, color=TEXT, h=25)
    panel(s, "Raw panel", 912, 586, 480, 340, "Raw message + action safety", accent=AMBER)
    txt(s, "Raw message", 936, 648, 432, "JobExecutionMessage\nk8s-job: example\ncreatedNew=false\nmissing=true", size=12, color=TEXT, h=92)
    txt(s, "Raw caveat", 936, 752, 432, "missing=true and createdNew=false are distinct evidence, not generic red/green states.", size=11, color=AMBER, h=40)
    button(s, "Delete button", 936, 830, 190, "Delete row", border=RED, text_color=RED, enabled=False)
    button(s, "Retry ledger button", 1142, 830, 226, "Retry execution", enabled=False)
    footer(s)
    return s


def scene_schedule() -> Scene:
    s = new_scene("03", "03 C Schedule observer + editor concept")
    header(s, "C  Schedule observer + editor concept", "Quartz registrations are separate from ledger rows • editing is a PROPOSED contract, not a current API", "03 / 06")
    panel(s, "Schedule panel", 48, 162, 600, 446, "Registered schedules • EXAMPLE DATA", accent=BLUE)
    table(s, "Schedule table", 72, 224, [190, 170, 190], ["Trigger", "Expression", "Next fire"], [
        ["nightly-batch", "0 0 2 * * ?", "02:00Z"],
        ["hourly-sync", "0 0 * * * ?", "03:00Z"],
        ["five-second-debug", "*/5 * * * * ?", "03:05Z"],
    ], row_h=62, header_h=34, font_size=10.2)
    txt(s, "Schedule debug note", 72, 478, 528, "The debug HelloWorldJob logs every five seconds without writing a Job row. Do not invent a ledger entry for it.", size=11.5, color=AMBER, h=54)
    txt(s, "Schedule api note", 72, 548, 528, "No schedule-management API was verified in the reviewed source.", size=11.5, color=MUTED, h=32)
    panel(s, "Next fire panel", 672, 162, 720, 446, "Next-fire explanation • read-only", accent=CYAN)
    txt(s, "Next fire value", 696, 224, 672, "2026-12-19 02:00:00Z", size=24, color=TEXT, weight=700, h=36)
    txt(s, "Next fire zone", 696, 268, 672, "Timezone and misfire policy must be explicit before editing is allowed.", size=12, color=MUTED, h=30)
    scene_y = 346
    s.line("Timeline line", 720, scene_y, 600, BORDER, height=4)
    for i, (label, color) in enumerate([("Now", GREEN), ("Next fire", CYAN), ("Following", BLUE)]):
        xx = 720 + i * 300
        s.circle(f"Timeline dot {i}", xx, scene_y - 8, 20, 20, color)
        txt(s, f"Timeline label {i}", xx - 40, scene_y + 28, 100, label, size=11, color=color, weight=700, h=22, align="center")
    txt(s, "Timeline explanation", 696, 442, 672, "CURRENT: Quartz can calculate schedule evidence. PROPOSED: expose the explanation in the operator UI without implying a new execution queue.", size=12, color=TEXT, h=58)
    badge(s, "Schedule readonly badge", 696, 536, "READ-ONLY CURRENT VIEW", GREEN, w=250)
    panel(s, "Editor panel", 48, 632, 600, 294, "Editor concept • disabled until API exists", accent=AMBER)
    for i, label in enumerate(["Cron expression", "Timezone", "Misfire policy", "Overlap policy"]):
        yy = 694 + i * 48
        txt(s, f"Editor label {i}", 72, yy, 170, label, size=11, color=MUTED, h=20)
        s.rect(f"Editor input {i}", 250, yy - 3, 350, 30, PANEL2, border=BORDER, radius=5)
        txt(s, f"Editor value {i}", 262, yy + 3, 326, "PROPOSED / not editable", size=11, color=AMBER, h=18)
    panel(s, "Policy panel", 672, 632, 720, 294, "Required editing contract", accent=AMBER)
    bullet_list(s, "Policy list", 696, 694, 672, [
        "Validate cron and timezone explicitly.",
        "Define misfire and overlap behavior; no backfire burst is implied.",
        "Require a new API and audit evidence before enabling save.",
        "Keep schedule identity separate from Job row identity.",
    ], size=11.5, gap=9)
    footer(s)
    return s


def scene_topology() -> Scene:
    s = new_scene("04", "04 D Execution topology")
    header(s, "D  Execution topology", "In-process execution and Kubernetes workloads have different lifecycles • reconcile instead of flattening them", "04 / 06")
    panel(s, "Topology panel", 48, 162, 1344, 424, "Two execution paths • CURRENT evidence", accent=PURPLE)
    panel(s, "Inline lane", 72, 224, 630, 316, "IN-PROCESS / INLINE", accent=BLUE, fill_color=PANEL2)
    bullet_list(s, "Inline list", 96, 286, 582, [
        "POST api/Jobs/execute saves a message and executes inline.",
        "Reviewed path does not visibly maintain status or duration.",
        "execute-async is not a durable queued-job API.",
        "Cooperative CancellationToken is not proof of end-to-end abort.",
    ], size=11.5, gap=9)
    panel(s, "K8s lane", 726, 224, 642, 316, "KUBERNETES / DEFAULT-OFF", accent=PURPLE, fill_color=PANEL2)
    bullet_list(s, "K8s list", 750, 286, 594, [
        "Image is required when the feature is enabled.",
        "Names derive from workload + trigger + scheduled fire time.",
        "Polling 15s • TTL 3600s • backoffLimit 2 (defaults).",
        "createdNew=false and missing=true stay distinct evidence.",
    ], size=11.5, gap=9, bullet_color=PURPLE)
    s.rect("Topology connector", 702, 366, 24, 4, CYAN)
    txt(s, "Topology connector label", 624, 552, 192, "reconcile between paths", size=10, color=CYAN, h=18, align="center")
    panel(s, "Reconciliation panel", 48, 610, 840, 316, "PROPOSED reconciliation drawer", accent=CYAN)
    bullet_list(s, "Reconciliation list", 72, 672, 792, [
        "Match correlation, trigger and scheduled fire identity before comparing outcomes.",
        "Show emitter, workload, Kubernetes Job name and raw terminal reason together.",
        "Never silently reuse a Kubernetes fire identity during retry.",
        "Log-only emit failures remain visible as missing ledger evidence.",
    ], size=11.5, gap=9)
    panel(s, "Evidence panel", 912, 610, 480, 316, "Evidence badges", accent=AMBER)
    badge(s, "Created badge", 936, 674, "createdNew=false", AMBER, w=210)
    badge(s, "Missing badge", 1162, 674, "missing=true", PURPLE, w=190)
    badge(s, "Terminal badge", 936, 714, "terminal reason", BLUE, w=190)
    badge(s, "Restart badge", 1142, 714, "restarts", RED, w=170)
    txt(s, "Evidence note", 936, 774, 432, "These are evidence fields, not automatic Failed transitions. Emit exceptions may be logged and swallowed.", size=11.5, color=AMBER, h=58)
    txt(s, "Evidence current", 936, 850, 432, "CURRENT source behavior • PROPOSED drawer interaction", size=11, color=MUTED, h=24)
    footer(s)
    return s


def scene_plugins() -> Scene:
    s = new_scene("05", "05 E Plugin runtime + security catalog")
    header(s, "E  Plugin runtime + security catalog", "Separate administration from operator execution • configuration can override the displayed defaults", "05 / 06")
    defaults = [
        ("SIGNATURES", "Not required by default", AMBER),
        ("ASSEMBLY CAP", "10 MiB default", CYAN),
        ("FILE TYPE", ".dll only by default", BLUE),
    ]
    for i, (label, value, color) in enumerate(defaults):
        x = 48 + i * 448
        panel(s, f"Default {i}", x, 162, 416, 126, None, accent=color)
        badge(s, f"Default badge {i}", x + 18, 180, label, color, w=170)
        txt(s, f"Default value {i}", x + 18, 222, 380, value, size=16, color=TEXT, weight=700, h=28)
        txt(s, f"Default note {i}", x + 18, 254, 380, "Check effective configuration", size=10.5, color=MUTED, h=18)
    panel(s, "Catalog panel", 48, 312, 880, 430, "Plugin catalog • EXAMPLE DATA", accent=GREEN)
    table(s, "Catalog table", 72, 374, [190, 150, 160, 310], ["Plugin", "State", "Evidence", "Action context"], [
        ["HelloWorld", "loaded", "debug job", "logs every five seconds"],
        ["MergeSort", "loaded", "sample executor", "inline execution example"],
        ["Rejected.dll", "rejected", "validation failure", "show file and reason"],
        ["Circuit example", "open", "EXAMPLE DATA", "reset needs confirmation"],
    ], row_h=56, header_h=34, font_size=10.2)
    txt(s, "Catalog caveat", 72, 682, 824, "Startup seeding allows discovered plugins into factories. Bulk refresh cannot fill a still-empty allow-list; show that caveat before refresh.", size=11.5, color=AMBER, h=40)
    panel(s, "Admin panel", 952, 312, 440, 430, "Admin + health evidence", accent=AMBER)
    txt(s, "Admin health", 976, 374, 392, "Rejected staged plugins can yield HTTP 200 with a Degraded liveness body naming rejected files.", size=12, color=TEXT, h=58)
    badge(s, "Degraded badge", 976, 446, "DEGRADED BODY", AMBER, w=200)
    button(s, "Refresh button", 976, 500, 392, "Refresh plugins", enabled=False)
    button(s, "Reset button", 976, 548, 392, "Reset circuit", enabled=False)
    txt(s, "Admin safety", 976, 606, 392, "PROPOSED actions require confirmation and before/after evidence. Rejected-plugin details stay visible until reload proves clearance.", size=11.5, color=AMBER, h=66)
    txt(s, "Admin current", 976, 694, 392, "CURRENT: validation, seeding and health source paths are documented in README.", size=11, color=MUTED, h=30)
    panel(s, "Plugin foot panel", 48, 766, 1344, 160, "Security rule", accent=RED)
    txt(s, "Plugin foot text", 72, 828, 1280, "Do not turn a catalog badge into proof of safety. Signatures, assembly size, allowed extensions, allow-list state and loader health are separate checks with configuration overrides.", size=13, color=TEXT, h=44)
    footer(s)
    return s


def scene_safety() -> Scene:
    s = new_scene("06", "06 Shared controls + action safety")
    header(s, "06  Shared controls + action safety", "Use this action matrix on every alternative • disabled means no verified contract, not a hidden implementation", "06 / 06")
    panel(s, "Action panel", 48, 162, 1344, 414, "Action matrix", accent=RED)
    table(s, "Action table", 72, 224, [220, 260, 400, 416], ["Control", "CURRENT contract", "PROPOSED UI rule", "Required evidence"], [
        ["Pause / resume", "Not verified", "Disabled until API exists", "Host and scheduler semantics"],
        ["Abort / cancel", "Cooperative token only", "Never claim end-to-end abort", "Plugin + K8s + ledger path"],
        ["Retry", "Not verified", "Confirm new execution identity", "Idempotency and fire identity"],
        ["Delete row", "Row deletion exists", "Separate destructive action", "Never label as Abort"],
        ["Schedule edit", "Not verified", "Disabled read-only concept", "Cron, zone, misfire, overlap"],
        ["Plugin refresh / reset", "Admin source paths vary", "Confirm before/after", "Allow-list and health evidence"],
    ], row_h=43, header_h=32, font_size=9.8)
    panel(s, "Confirmation panel", 48, 600, 640, 326, "Confirmation pattern", accent=AMBER)
    bullet_list(s, "Confirmation list", 72, 662, 592, [
        "State the object and exact action in plain language.",
        "Show correlation, trigger and fire identity before retry.",
        "Require explicit confirmation for destructive or admin actions.",
        "Return before/after evidence and keep failures visible.",
    ], size=11.5, gap=10, bullet_color=AMBER)
    button(s, "Confirm button", 72, 856, 250, "Confirm action", border=AMBER, text_color=AMBER, enabled=False)
    button(s, "Cancel button", 340, 856, 250, "Cancel", enabled=True)
    panel(s, "Contract panel", 712, 600, 680, 326, "Definition of done for a real control", accent=GREEN)
    bullet_list(s, "Contract list", 736, 662, 632, [
        "Document the endpoint or host contract and authorization.",
        "Define status transitions and duration ownership.",
        "Define idempotency, cancellation and Kubernetes behavior.",
        "Add audit evidence and negative-path tests before enabling.",
        "Keep CURRENT and PROPOSED badges visually distinct.",
    ], size=11.5, gap=8, bullet_color=GREEN)
    footer(s, "Shared safety controls • proposed actions stay disabled until verified • generated preview, not a Penpot screenshot")
    return s


def build_scenes() -> list[Scene]:
    return [scene_comparison(), scene_cockpit(), scene_ledger(), scene_schedule(),
            scene_topology(), scene_plugins(), scene_safety()]


BASE64_GUIDE = """## GitHub PR base64 representation

The available GitHub connector UTF-8-encodes file content and changed binary probe bytes. For this delivery, the two binary deliverables are therefore stored in the PR as base64 text, by explicit delivery choice:

- `pluginjobrunner-operator-control-concepts.penpot.base64`
- `pluginjobrunner-operator-control-concepts-pack.zip.base64`

These `.base64` files are **not directly importable Penpot or ZIP files**. From the repository root, run:

```bash
python3 tools/operator-control-concepts/decode_binaries.py
```

The decoder reads the expected hashes from `delivery-audit.json`, restores the raw `.penpot` and `.zip` files beside the base64 files, verifies ZIP CRCs and every pack-member hash, and then checks every entry in `checksums.sha256`. It refuses to overwrite a different existing file. To verify manually afterward, run `cd docs/operator-control-concepts && sha256sum -c checksums.sha256`.

The raw binary files are intentionally omitted from the PR tree; only their base64 representations are committed. The complete pack still contains the raw native candidate when the outer pack is decoded. Regeneration writes both raw files and their base64 siblings locally so the audits can verify both representations.

"""


def write_readme(path: Path, native_path: Path, entries: int, layers: int) -> None:
    content = (HERE / "README.template.md").read_text(encoding="utf-8")
    content = content.replace(
        "- This is a **regenerated package** after the earlier sandbox files were cleared. It supersedes the earlier local candidate; use the hashes in this package, not the earlier conversation hashes.",
        "- This regeneration supersedes all earlier local candidates after sandbox resets. Use only the hashes in this package and its delivery reports, not earlier conversation hashes.")
    content = re.sub(r"SHA-256: `[0-9a-f]{64}`", f"SHA-256: `{sha256(native_path)}`", content, count=1)
    content = re.sub(r"Pages: 7; editable child layers: \d+; native ZIP entries: \d+",
                     f"Pages: 7; editable child layers: {layers}; native ZIP entries: {entries}", content, count=1)
    content = (content.replace("{{NATIVE_SHA}}", sha256(native_path))
               .replace("{{LAYER_COUNT}}", str(layers)).replace("{{ENTRY_COUNT}}", str(entries)))
    content = content.replace(
        "- `pluginjobrunner-operator-control-concepts.penpot`: seven-page editable Penpot-native candidate.",
        "- `pluginjobrunner-operator-control-concepts.penpot.base64` and `pluginjobrunner-operator-control-concepts-pack.zip.base64`: committed text representations of the two binary deliverables.\n"
        "- `tools/operator-control-concepts/decode_binaries.py`: restores and verifies the raw binary files.")
    content = content.replace("## Compatibility and verification limits", BASE64_GUIDE + "## Compatibility and verification limits")
    path.write_text(content, encoding="utf-8")


def write_html(path: Path, scenes: list[Scene], names: list[str]) -> None:
    cards = []
    for scene, name in zip(scenes, names):
        cards.append(f'<section><h2>{html.escape(scene.name)}</h2><a href="previews/{name}"><img src="previews/{name}" alt="{html.escape(scene.name)} generated preview"></a><p><a href="previews/{name}">Open SVG</a></p></section>')
    content = """<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>PluginJobRunner operator concepts</title>
<style>body{margin:0;background:#0b0f14;color:#e6edf3;font:14px/1.5 Arial,sans-serif}main{max-width:1500px;margin:auto;padding:28px}h1{font-size:26px}h2{font-size:16px;color:#39d0d8}.notice{padding:14px 18px;border:1px solid #f6c85f;background:#162230;color:#f6c85f;border-radius:8px}section{margin:26px 0}img{display:block;width:100%;height:auto;border:1px solid #263645;border-radius:8px}a{color:#6ca8ff}code{color:#f6c85f}</style></head>
<body><main><h1>PluginJobRunner operator control concepts</h1>
<p class="notice"><strong>Regenerated package. Generated previews, not Penpot screenshots.</strong> CURRENT = reviewed source; PROPOSED = concept only; all run values are EXAMPLE DATA. The native .penpot file has not been import-tested in Penpot. In the PR, decode the two .base64 files before using the binaries.</p>
<p><a href="{{README}}">README / decision guide</a> | <a href="validation-report.md">Validation</a> | <a href="archive-audit.md">Archive audit</a> | <a href="delivery-audit.md">Delivery audit</a></p>
{{CARDS}}
</main></body></html>"""
    content = content.replace("{{README}}", README_NAME).replace("{{CARDS}}", "\n".join(cards))
    path.write_text(content, encoding="utf-8")


def write_validation(base: Path, scenes: list[Scene], metrics: list[dict], validator: Validator,
                     export_info: dict, native: Path) -> None:
    report = {
        "status": "PASS" if validator.failed == 0 else "FAIL",
        "repository": "DevelApp-ai/PluginJobRunner", "baseline": BASELINE,
        "regenerated": True, "nativeFile": NATIVE_NAME, "nativeSha256": sha256(native),
        "checksPassed": validator.passed, "checksFailed": validator.failed,
        "failures": validator.failures, "pages": metrics, "export": export_info,
        "importLimits": {"maxZipEntries": 500000, "maxTextEntryBytes": 20*1024*1024,
                         "maxTextTotalBytes": 500*1024*1024, "maxBinaryEntryBytes": 100*1024*1024},
        "limitations": [
            "Official @penpot/library was not executed.", "The native file was not imported into Penpot.",
            "Penpot rendering was not visually inspected.", "SVG files are generated previews, not Penpot screenshots.",
            "Validation covers the implemented schema subset and scene/layout invariants, not every Penpot schema or runtime behavior.",
        ],
    }
    base.with_suffix(".json").write_text(json.dumps(report, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    lines = ["# Validation report", "", f"**Status: {report['status']}**", "",
             f"- Checks passed: {validator.passed}", f"- Checks failed: {validator.failed}",
             f"- Pages: {len(scenes)}", f"- Native ZIP entries: {export_info['entries']}",
             f"- Shape entries including roots/boards: {export_info['shapeEntries']}",
             f"- Builder migrations: {export_info['migrationCount']}", f"- Native SHA-256: `{report['nativeSha256']}`", "",
             "## Pages", "", "| Page | Editable child layers | Text layers | Text collisions |", "| --- | ---: | ---: | ---: |"]
    for metric in metrics:
        lines.append(f"| {metric['name']} | {metric['layers']} | {metric['textLayers']} | {len(metric['textCollisions'])} |")
    lines += ["", "## Limitations", ""] + [f"- {x}" for x in report["limitations"]]
    if validator.failures:
        lines += ["", "## Failures", ""] + [f"- {x['check']}: {x['context']}" for x in validator.failures]
    base.with_suffix(".md").write_text("\n".join(lines) + "\n", encoding="utf-8")


def main() -> None:
    if DIST.exists():
        shutil.rmtree(DIST)
    (DIST / "previews").mkdir(parents=True)
    scenes = build_scenes()
    validator = Validator()
    metrics = [validate_scene(scene, validator) for scene in scenes]
    migrations = json.loads((HERE / "migrations.json").read_text(encoding="utf-8"))
    native = DIST / NATIVE_NAME
    export_info = export_penpot(FILE_ID, FILE_NAME, scenes, migrations, native, GENERATED_BY)
    layers = sum(m["layers"] for m in metrics)
    write_validation(DIST / "validation-report", scenes, metrics, validator, export_info, native)
    if validator.failed:
        print(json.dumps({"status": "FAIL", "failed": validator.failed, "failures": validator.failures[:50]}, indent=2))
        raise SystemExit(1)
    preview_names = [f"{scene.key}.svg" for scene in scenes]
    for scene, name in zip(scenes, preview_names):
        (DIST / "previews" / name).write_text(render_svg(scene), encoding="utf-8")
    write_html(DIST / "preview.html", scenes, preview_names)
    write_readme(DIST / README_NAME, native, export_info["entries"], layers)
    archive_report, delivery_report = run_all_audits(DIST)
    if archive_report["status"] != "PASS" or delivery_report.get("status") != "PASS":
        print(json.dumps({"status": "FAIL", "archive": archive_report, "delivery": delivery_report}, indent=2))
        raise SystemExit(1)
    pack = DIST / PACK_NAME
    result = {"status": "PASS", "pages": len(scenes), "editableChildLayers": layers,
              "shapeEntriesIncludingRootsBoards": export_info["shapeEntries"], "nativeEntries": export_info["entries"],
              "sceneChecksPassed": validator.passed, "sceneChecksFailed": validator.failed,
              "archiveChecksPassed": archive_report["checksPassed"], "archiveChecksFailed": archive_report["checksFailed"],
              "deliveryChecksPassed": delivery_report["checksPassed"], "deliveryChecksFailed": delivery_report["checksFailed"],
              "nativeSha256": sha256(native), "packSha256": sha256(pack), "fileId": FILE_ID,
              "packMembers": delivery_report["packEntries"],
              "nativeBase64Sha256": sha256(DIST / (NATIVE_NAME + ".base64")),
              "packBase64Sha256": sha256(DIST / (PACK_NAME + ".base64"))}
    if not REPO_MODE:
        (DIST / "build-result.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main()
