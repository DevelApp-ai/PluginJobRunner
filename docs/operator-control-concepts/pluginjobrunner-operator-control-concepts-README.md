# PluginJobRunner operator control concepts

Editable UI/UX alternatives for **DevelApp-ai/PluginJobRunner itself**. This package does not design Taskhandler + PluginJobRunner and does not carry over Taskhandler-only SQLite, `taskhandler:auto`, global-pause, MaxConcurrentRuns or checkpoint-retry assumptions.

## Regeneration and baseline

- Reviewed repository baseline: [`29e528f1f478563f1fb2d212ca164005065ab94b`](https://github.com/DevelApp-ai/PluginJobRunner/tree/29e528f1f478563f1fb2d212ca164005065ab94b).
- This regeneration supersedes all earlier local candidates after sandbox resets. Use only the hashes in this package and its delivery reports, not earlier conversation hashes.
- **CURRENT** means behavior found in the reviewed source. **PROPOSED** means a UI/interaction concept that needs a new or verified API contract. **EXAMPLE DATA** marks every displayed run, count, plugin and timestamp.
- Native file: `pluginjobrunner-operator-control-concepts.penpot`  
  SHA-256: `1db22dbbd5ad01908b0541d99a9dd0009b48d54c676414ec192c9427882fe694`  
  Pages: 7; editable child layers: 627; native ZIP entries: 650.

## Pages and recommended mix

| Page | Alternative | Strongest idea to reuse |
| --- | --- | --- |
| 00 | Comparison + evidence model | Choose ideas explicitly; keep ledger, scheduler, health and Kubernetes evidence distinct. |
| 01 | A Operator cockpit | Use as the shell: health strip, exception queue and selected-job summary. |
| 02 | B Job ledger + detail | CorrelationId, EmittedBy, TriggerId and raw JobExecutionMessage before action buttons. |
| 03 | C Schedule observer + editor concept | Next-fire explanations; editing remains proposed and disabled. |
| 04 | D Execution topology | Reconciliation drawer for in-process versus Kubernetes lifecycles. |
| 05 | E Plugin runtime + security catalog | Separate admin catalog with rejection, cache and circuit-breaker evidence. |
| 06 | Shared controls + action safety | Use the action matrix and confirmation pattern on every page. |

**Recommended mix:** A shell + B correlation/evidence detail + C read-only next-fire explanation + D reconciliation drawer + E separate admin catalog + page 06 safety controls everywhere.

## CURRENT repository behavior used by the designs

- **PostgreSQL, not SQLite.** `JobDbContext` uses Npgsql. Startup migration is default-on and fail-fast after the configured retry window. Sources: [Startup](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobRunner/Startup.cs), [appsettings](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobRunner/appsettings.json), [migration service](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobRunner/Database/DatabaseMigrationService.cs).
- **Job evidence.** Fields include JobId, Enqueued, JobExecutionDuration, JobStatus, JobExecutor, JobData, JobExecutionMessage, CorrelationId, EmittedBy, TriggerId, TriggerExpression, NextFireAtUtc and LastOutcomeAtUtc. Stored status values are Pending=0, Running=1, Success=2 and Failed=3. Sources: [Job](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobExecutorModel/Job.cs), [JobStatus](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobExecutorModel/JobStatus.cs).
- **Synchronous execution is not a durable queue.** `POST api/Jobs/execute` creates a row, executes inline and saves the response message; the reviewed path does not visibly maintain status/duration. `execute-async` still calls synchronous `ExecuteJob` and is not a durable queued-job API. Source: [JobsController](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobRunner/Controllers/JobsController.cs).
- **Quartz registrations are separate from ledger rows.** Schedules come from registered `JobSchedule` objects. The debug `HelloWorldJob` runs every five seconds and only logs; it does not write a Job row. No schedule-management API was verified. Sources: [Startup](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobRunner/Startup.cs), [QuartzHostedService](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobRunner/Quartz/QuartzHostedService.cs), [HelloWorldJob](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobRunner/Quartz/HelloWorldJob.cs).
- **Health requires body inspection.** `/health/live` covers Quartz + plugin loader; `/health/ready` covers PostgreSQL; `/health` aggregates both. Rejected staged plugins can produce HTTP 200 with a Degraded liveness body naming rejected files. Anonymous probe exemption is default-off. Sources: [Startup](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobRunner/Startup.cs), [plugin health](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobRunner/HealthChecks/PluginLoaderHealthCheck.cs), [API-key middleware](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobRunner/ApiSecurity/ApiKeyMiddleware.cs).
- **Plugin security and seeding.** Defaults are signatures not required, 10 MiB assembly cap and `.dll` only; configuration can override them. Startup seeding allows discovered plugins into the factories. The source warns that bulk refresh cannot fill a still-empty allow-list. Sources: [Startup](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobRunner/Startup.cs), [seeding service](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobRunner/JobExecutionFactory/PluginFactorySeedingService.cs), [failure state](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobRunner/JobExecutionFactory/PluginValidationFailureState.cs).
- **Kubernetes is default-off and has a different lifecycle.** Enabling it requires `Image`. Names derive from workload + trigger + scheduled fire time; existing-name conflicts record `createdNew=false`. The monitor polls every 15 seconds by default, with TTL 3600s and backoffLimit 2. Terminal reasons/restarts are written to JobExecutionMessage. `missing=true` is not automatically Failed. Emit exceptions are logged and swallowed, so a failed fire can be log-only with no row. Sources: [options](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobRunner/appsettings.json), [name factory](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobRunner/Kubernetes/KubernetesJobNameFactory.cs), [emit job](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobRunner/Kubernetes/KubernetesEmitJob.cs), [record store](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobRunner/Kubernetes/KubernetesJobRecordStore.cs), [status monitor](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobRunner/Kubernetes/KubernetesJobStatusMonitor.cs).
- **No verified operator pause/resume/abort/job-retry API.** DELETE is row deletion, not cancellation. `IJobExecutionContext` has a cooperative CancellationToken, but the UI must not claim that this alone provides end-to-end operator abort. Sources: [JobsController](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/JobRunner/Controllers/JobsController.cs), [execution context](https://github.com/DevelApp-ai/PluginJobRunner/blob/29e528f1f478563f1fb2d212ca164005065ab94b/PluginInterface/IJobExecutionContext.cs).

## PROPOSED interaction and safety rules

1. Keep CURRENT and PROPOSED badges visually distinct. Proposed pause/resume/abort/retry and schedule editing are disabled until real contracts exist.
2. Retry must state whether it creates a new execution. Require correlation/trigger/fire identity and an idempotency decision; never silently reuse a Kubernetes fire identity.
3. Abort/cancel requires a verified cancellation path through plugin cooperation and, where applicable, Kubernetes deletion plus ledger transition. The cooperative token alone is not presented as proof.
4. Delete row is a separate destructive action and is never labeled Abort.
5. Schedule editing requires a new API plus explicit cron validation, timezone, misfire and overlap policies. No backfire burst is implied.
6. Plugin refresh and circuit reset require confirmation and before/after evidence. Rejected-plugin health details stay visible until a reload proves they cleared.
7. HTTP 200 with a Degraded body remains a warning. `missing=true`, `createdNew=false`, terminal reasons and restarts remain distinct evidence rather than generic red/green badges.

## Files and rebuilding

- `pluginjobrunner-operator-control-concepts.penpot.base64` and `pluginjobrunner-operator-control-concepts-pack.zip.base64`: committed text representations of the two binary deliverables.
- `tools/operator-control-concepts/decode_binaries.py`: restores and verifies the raw binary files.
- `preview.html` and `previews/*.svg`: offline generated previews; **not Penpot screenshots**.
- `validation-report.json` and `.md`: scene, schema-subset, geometry and text-layout checks.
- `archive-audit.json` and `.md`: independent actual-native-ZIP inspection.
- `pack-manifest.json`: SHA-256 for every other pack member.
- `delivery-audit.json` / `.md` and `checksums.sha256`: final pack CRC, members and hashes; delivery audit is outside the pack to avoid a self-referential hash.
- `tools/operator-control-concepts/`: standard-library generator and migration list used to regenerate this package.

From the repository root, run `python3 tools/operator-control-concepts/build_package.py`. The generator writes to `docs/operator-control-concepts/` and uses no third-party packages.

## GitHub PR base64 representation

The available GitHub connector UTF-8-encodes file content and changed binary probe bytes. For this delivery, the two binary deliverables are therefore stored in the PR as base64 text, by explicit delivery choice:

- `pluginjobrunner-operator-control-concepts.penpot.base64`
- `pluginjobrunner-operator-control-concepts-pack.zip.base64`

These `.base64` files are **not directly importable Penpot or ZIP files**. From the repository root, run:

```bash
python3 tools/operator-control-concepts/decode_binaries.py
```

The decoder reads the expected hashes from `delivery-audit.json`, restores the raw `.penpot` and `.zip` files beside the base64 files, verifies ZIP CRCs and every pack-member hash, and then checks every entry in `checksums.sha256`. It refuses to overwrite a different existing file. To verify manually afterward, run `cd docs/operator-control-concepts && sha256sum -c checksums.sha256`.

The raw binary files are intentionally omitted from the PR tree; only their base64 representations are committed. The complete pack still contains the raw native candidate when the outer pack is decoded. Regeneration writes both raw files and their base64 siblings locally so the audits can verify both representations.

## Compatibility and verification limits

- Target reference: Penpot file version 67, `@penpot/library` 1.3.0-era builder, official source gitHead `55fb8c46fcb3a5d496538fb14433e854468fbf5a`; manifest honestly identifies the custom generator.
- The ZIP uses the official v3 layout: manifest, file JSON, page JSON and one JSON per shape. It contains flat editable rect/circle/text layers plus root/board frames; no groups, paths, images or linked components.
- Confirmed import defaults from official source: 500,000 ZIP entries, 20 MiB per text entry, 500 MiB total text and 100 MiB per binary entry. Actual usage is in the audit reports. Sources: [binfile common](https://github.com/penpot/penpot/blob/55fb8c46fcb3a5d496538fb14433e854468fbf5a/backend/src/app/binfile/common.clj), [binfile v3](https://github.com/penpot/penpot/blob/55fb8c46fcb3a5d496538fb14433e854468fbf5a/backend/src/app/binfile/v3.clj).
- **Limitation:** the official `@penpot/library` was not executed, the file was not imported into Penpot, and Penpot rendering was not visually inspected. Structural and independent archive checks do not prove application compatibility. Generated SVGs are previews only. Text may reflow when edited in Penpot.

