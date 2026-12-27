# PluginJobRunner

Sample project for [RuntimePluggableClassFactory](https://github.com/DevelApp-dk/RuntimePluggableClassFactory). The short description og RuntimePluggableClassFactory is to make it easier to work on plugin executable frameworks. It is a part of my overall aim that developers mainly work on what gives the business value mainly user experience, business rules, integration, orchistration and data avoiding as much plumming code as possible. Plumming code in my experience accounts for 25-90 % of a developers work and typically gives almost 0 % value for the business.

## Project setup
- PluginInterface: Carries the general IJobExecutor and IJobExecutionContext used to make the individual JobExecutors
- JobExecutorModel: Includes the domain model (and because dual database access also the ef database context and migrations)
- JobExecutor: Project for containing the individual JobExecutor implementations (here only the MergeSortArray)
- JobExecutorTest: Project for containing the unit tests for the JobExecutor project
- JobRunner: OpenApi server responsible for scheduling and running the jobs

## Design
To make it easier to test the functionality of the individual job function it has been made as a plugin. To facilitate easier use of plugins I have chosen to use a library I have developed for this called [RuntimePluggableClassFactory](https://github.com/DevelApp-dk/RuntimePluggableClassFactory).

The JobRunner is responsible for checking regularly if there has come new jobs in the database, load the JobExecutor and execute the job based on the data. It is not possible to determine if a nano-service system better made on a actor or virtual actor system or a microservice system and as it is not included in the requirements. I have decided to use a WebApi as a microservice for the JobRunner. I will use the Quartz.Net as a hosted service [Quartz.Net](https://www.quartz-scheduler.net/) serving as the timer service. In a production environment this would be inside the secured zone accessable from the DMZ where the Frontend runs. 

The Quartz setup and use is modified from [Creating a Quartz.NET hosted service with ASP.NET Core by Andrew Lock](https://andrewlock.net/creating-a-quartz-net-hosted-service-with-asp-net-core/) as his version allows for constructor dependency injection for jobs. His version is explains having the jobs created in the startup which is ok for some jobs but again have the problem that changing a job recycles the application pool. For a configurable job runner that is not acceptable. The problem is mainly a WebApi problem as the service is configured to wait for the jobs finish the run. Use of the [DisallowConcurrentExecution] might cause a problem but also solves a problem on a jobrunner.

The JobRunner Startup on development is set to create the database if missing run migrations on the database. The Jobs store runs on PostgreSQL (Npgsql EF Core provider, PJR #29; decision 2026-11-29); SQL Server is no longer supported.

There should be a frontend WebApi server for relaying the Api from the JobRunner service. The Frontend server in a production environment be a frontend server in a DMZ zone. As it would have somewhat the same as is done in the JobRunner in terms of the Api and just asa proxy it is seen as trivial and not included.

## Implementation notes
Job processing will be handed off to a job scheduler, in this case a timed version [Quartz.Net](https://www.quartz-scheduler.net/) as it can be configured to run in memory and persisted in database and be used for much more of scheduling.

Logging will be done using Serilog as it is rather configurable and easy to work with. It logs to file in the JobRunner project in the log folder. File logging will not occur if security is set to not allow serilog to create the log folder. Logging levels are different on production and development and controlled in the appsettings.json file and appsettings.Development.json file. Operationswise a dynamic setting of the loglevels would be nice to have as a normal change in the configurations will make a .net server recycle the application pool desturbing execution for normal users.

Unit testing needs to cover business rules or key components. This rule only has one key component which is the sorting of the array. It is possible to make an integration test of putting data into the scheduler but that will not be included.

Unit testing is done using XUnit (base testing), AutoFixture (easier unit testing setup), Moq (Mocking framework without shims support)

## How to use

The plugin folder is configured by precedence (issue #21): the `JOBRUNNER_PLUGIN_DIRECTORY` environment variable first, then the `PluginDirectory` config key, then `./Plugins`. Relative values are resolved against the current directory, so a bare `dotnet JobRunner.dll` no longer crashes on the default.

### Startup in Visual Studio
Press F5 in Visual Studio when solution has started up.
Visual studio will startup with Swagger. Under the startup it shows the precise ports used as they might be different depending on the system running it. Default SSL setting on the WebApi needs a selfsigned SSL certificate that Visual Studio can generate automatically.

To use the Api from the OpenApi UI you need to authorize using the green button in the upper right corner with the ApiKey (defined in appsettings which is "Secret"). Click Close when you have entered the key. At this time it is possible to use all the functions of the Api

## Migrations
Migrations are created with ```dotnet ef migrations add InitialCreate -s ../JobRunner -o data -v``` in the JobExecutorModel project
Migrations are done with ```dotnet ef database update -s ../JobRunner``` in the JobExecutorModel project (design-time provider is set by `JobDbContextFactory`; `ConnectionStrings:JobDatabase` must point at the PostgreSQL instance)

## Packaging and releases
The solution ships as both NuGet packages and an executable:

- DevelApp.PluginJobRunner.Interface (PluginInterface) - the IJobExecutor contract that job plugin projects implement
- DevelApp.PluginJobRunner.Model (JobExecutorModel) - the EF Core job model and JobDbContext
- DevelApp.PluginJobRunner.Executors (JobExecutor) - the sample MergeSortArray executor plugin

Publishing follows the org-standard pipeline (see RuntimePluggableClassFactory). Every push to main packs and signs the packages (Certum cloud code signing) and publishes them to the GitHub Packages feed; stable versions are also published to NuGet.org. The JobRunner itself is an ASP.NET Core web app and is not packed; each GitHub Release also carries self-contained JobRunner binaries (win-x64 zip and linux-x64 tar.gz, with the sample plugins pre-deployed into Plugins) and a container image is pushed to ghcr.io/develapp-ai/pluginjobrunner.

Consuming the packages from the org feed requires authentication with a GitHub PAT with read:packages:

    dotnet nuget add source --username <github-user> --password <token> --store-password-in-clear-text --name github-packages https://nuget.pkg.github.com/DevelApp-ai/index.json

Running the container needs the database connection string:

    docker run -e "ConnectionStrings__JobDatabase=Host=<postgres-host>;Port=5432;Database=JobDatabase;Username=...;Password=..." -p 8080:8080 ghcr.io/develapp-ai/pluginjobrunner:latest

### API key and health probes (Kubernetes)

All API requests require an `ApiKey` header, validated against the `JOBRUNNER_API_KEY` environment variable (preferred) or the `ApiKey` configuration key.

Three health endpoints are mapped:

* `/health/live` — liveness: process, Quartz scheduler and plugin loader only. Stays green during a database outage, so a kubelet liveness probe never restarts the pod because PostgreSQL is down.
* `/health/ready` — readiness: database availability. Returns 503 while the database is unreachable.
* `/health` — full aggregate of both (kept for backwards compatibility).

Kubernetes probes cannot send an `ApiKey` header, so the health endpoints can be exempted from the key check. The exemption is opt-in and **default-off** (org G4):

    docker run \
      -e "ConnectionStrings__JobDatabase=Host=<postgres-host>;Port=5432;Database=JobDatabase;Username=...;Password=..." \
      -e "JOBRUNNER_API_KEY=<secret>" \
      -e "JOBRUNNER_ALLOW_ANONYMOUS_HEALTH_PROBES=true" \
      -p 8080:8080 ghcr.io/develapp-ai/pluginjobrunner:latest

(equivalently the config key `ApiSecurity:AllowAnonymousHealthProbes`, or environment `ApiSecurity__AllowAnonymousHealthProbes=true`). Only paths under `/health` are exempt; every other endpoint still requires the API key. Suggested probe wiring:

    livenessProbe:
      httpGet: { path: /health/live, port: 8080 }
    readinessProbe:
      httpGet: { path: /health/ready, port: 8080 }

### Default-off operator evidence API (PJR #46)

Every `/api/operator` route returns 404 while `OperatorUi:Enabled` is `false`, which is the production default. Setting `OperatorUi__Enabled=true` exposes only the read-only evidence endpoints below. The existing `ApiKey` header middleware still runs after the feature-flag middleware, so enabling the flag does not bypass or replace authentication. This slice adds no browser authentication and no mutation route.

* `GET /api/operator/overview` returns real aggregate, liveness and readiness health evidence. Entries retain status, tags, description, data, duration and exception evidence. Degraded is not flattened to Healthy or Unhealthy, and an empty liveness/readiness group is Degraded with an explanation.
* `GET /api/operator/jobs` returns the job ledger with deterministic Enqueued-descending/JobId-descending paging. `page` defaults to 1 (maximum 1,000,000), `pageSize` defaults to 50 (maximum 200), and exact `correlationId`, `triggerId`, `emittedBy` and `executor` filters are available. Invalid paging or filter values return 400.
* `GET /api/operator/jobs/{id}` returns one job's detail. Raw `JobData` is confined to this authenticated detail response; list items never contain it. Both list and detail retain the execution message and schedule/correlation evidence.

`OperatorUi:Enabled` is a temporary rollout flag under DevelApp-Repo-Global #111. Remove the flag and its configuration after the full operator UI rollout instead of leaving it indefinitely.

### Automatic database migration (PJR #31)

The runner applies its EF Core migrations automatically at host startup, **before Kestrel accepts requests**, in every environment (on by default; Lars's decision 2026-11-30). `MigrateAsync` creates the database if it does not exist yet, so a fresh PostgreSQL deployment (the rig's PostgreSQL pod, a local `docker run postgres`) needs no external schema step. With no pending migrations the pass is a no-op, so pod restarts (the chaos/checkpoint suite's restart case) migrate nothing and start immediately.

Fail-fast semantics: while PostgreSQL is unreachable, attempts are retried every `Database:MigrateRetryDelaySeconds` (default 5s) inside a `Database:MigrateTimeoutSeconds` budget (default 60s). If migration has not succeeded by then, host startup **fails** and the pod restarts - an unreachable database stays visible as a crashloop instead of quietly degrading readiness.

Concurrent replicas are serialized with a PostgreSQL advisory lock (`pg_advisory_lock`), so a rolling update's overlap cannot race two `MigrateAsync` transactions.

Configuration keys (env: `Database__AutoMigrate`, `Database__MigrateTimeoutSeconds`, `Database__MigrateRetryDelaySeconds`):

| Key | Default | Meaning |
| --- | --- | --- |
| `Database:AutoMigrate` | `true` | Apply migrations at startup; `false` hands schema ownership to an external step (e.g. `dotnet ef database update`) |
| `Database:MigrateTimeoutSeconds` | `60` | Startup retry budget before failing fast |
| `Database:MigrateRetryDelaySeconds` | `5` | Delay between attempts while the database is unreachable |

Notes:

* The old Development-only `CanConnect/Migrate/EnsureCreated` dance is gone. `EnsureCreated` was removed by design: the schema it creates carries no `__EFMigrationsHistory`, so the next `Migrate()` call fails on the existing table. A development database previously created with `EnsureCreated` must be dropped once.
* The migration pass needs a user with `CREATE DATABASE` privilege when the database does not exist yet, and `CREATE` on the schema otherwise.

### Kubernetes job executor (PJR #19, decision DevelApp-Repo-Global #89)

The runner can materialize Quartz schedules as `batch/v1` Jobs on a target cluster and report their status back into the shared job record. The whole module is opt-in and **default-off** (org G4): set `KubernetesJobExecutor:Enabled` (or env `KubernetesJobExecutor__Enabled=true`) plus `KubernetesJobExecutor:Image` (env `KubernetesJobExecutor__Image`). With `Enabled=false` no Kubernetes client, Quartz job or monitor is registered.

How it works:

* A Quartz job source (`KubernetesJobExecutor:EmitCronExpression`, default once a minute) fires and creates a `batch/v1` Job named deterministically from `(WorkloadId, TriggerId, scheduled fire time)` — RFC 1123 compliant, max 63 chars.
* **Idempotency / no double-fires:** the same fire always computes the same Job name; if the Job already exists (re-schedule after a workload move between clusters, or a duplicate fire) the create conflict is detected and recorded as `createdNew=false` instead of creating a second Job.
* **Workload portability:** executor identity is workload-scoped (`WorkloadId`), and the target cluster travels with the workload definition — `KubeConfigPath`/`KubeContext` override the in-cluster service account for cross-cluster moves. In-cluster, the pod's service account namespace is used unless `Namespace` is set.
* **Observability:** every fire and status observation is written to the Job row (`k8s-job:` marker in `JobExecutionMessage`, carrying the batch/v1 Job name, terminal reason, terminal message and container restart count), so status stays visible after a move; a Job that disappears before terminal observation (e.g. TTL-GC) is marked `missing=true` rather than blocking the monitor.
* Created Jobs carry labels (`app.kubernetes.io/managed-by=pluginjobrunner`, workload/correlation/trigger labels) and env vars (`PJR_WORKLOAD_ID`, `PJR_TRIGGER_ID`, `PJR_CORRELATION_ID`, `PJR_JOB_EXECUTOR`, `PJR_JOB_DATA`, `PJR_SCHEDULED_FIRE_UTC`, …) so the workload container can act on the shared-contract metadata. `ttlSecondsAfterFinished` (default 3600) lets the cluster garbage-collect finished Jobs.

RBAC (least privilege, matches the k8s-testkit job-runner Role): jobs `create`/`get`/`list`/`update`, pods `get`/`list`; no direct pod create.

## Shared substrate contract (decision DevelApp-Repo-Global #89)

PJR carries the org-standard job execution contract shared by LaunchMobile-Platform and Taskhandler:

* **IJobExecutionContext is now a concrete contract** (previously an empty stub): job id, correlation id (cross-host, also the OpenTelemetry trace attribute), plugin name, emitting host, trigger identity and expression, enqueue time, cancellation, host-provided properties, and a simple execution log. `JobExecutionContext` is the default implementation; hosts may provide their own.
* **JobExecutorModel carries schedule/trigger metadata**: `CorrelationId` (indexed), `EmittedBy`, `TriggerId`, `TriggerExpression`, `NextFireAtUtc`, `LastOutcomeAtUtc` — additive nullable columns, one EF migration (`20261127120000_ScheduleMetadataAdded`). A portable job record is one Job row.
* **Telemetry**: `JobRunner.Telemetry.JobTelemetry` exposes `System.Diagnostics.ActivitySource` "DevelApp.PluginJobRunner" and starts one activity per job execution with stable tag keys (`pjr.job.correlation_id` etc.). No OpenTelemetry package dependency; consumers register the OTel .NET SDK tracer with the source name.

## Defects and todos
* Use of JsonschemaBuilder for validating input data for job and providing typed support for both input and output. JsonSchemaBuilder might need an upgrade
* ApiKey is read from configuration file
* WebApi and JobRunner writes out unneeded headers "server: Microsoft-IIS/10.0", "x-firefox-spdy: h2", "x-powered-by: ASP.NET" which should be limited to development or removed all together
* jobData and returnedJobData in IJobExecutor is a string instead of inforced as Json. Is JsonValue from Manatee.Json useful ?
* IJobExecutionContext only exists because of mocking framework used for testing does not support shims so mocking framework should be changed
* ~~RuntimePluggableClassFactory has two important implementation limitations (for my use it is defects):~~ **RESOLVED in v2.1.0**
  - ~~All dlls in the plugin library and their dependencies are loaded into memory and not filtered on which are approved~~ **RESOLVED**: Now uses IPluginSecurityValidator with multi-level validation
  - ~~Plugin library is only loaded at startup so the application needs to be restarted to add or remove functionality~~ **RESOLVED**: v2.0.0 added UnloadPlugin(), UnloadAllPlugins(), and PluginWatcher for hot-swapping
* ~~Failing JobExecutor should not be killing the whole application. Stability should be investigated more~~ **RESOLVED**: JobExecutorFactory now uses error event handlers (PluginLoadingFailed, SecurityValidationFailed, PluginInstantiationFailed) for graceful degradation without crashes
* More consistent naming
* IJobExecutionContext is not implemented and is only a stub
* ApiKey security in own Nuget as used often eventhough it is fairly simple code 
* Model should have the Job split into two so that definition JobExecutor and JobData is not in the same place as the execution data JobExecutionDuration but as Quartz.Net data model will take over when jobs gets persisted it is not in focus.
* There is no support for calling a specific version of the JobExecutor and RuntimePluggableClassFactory will always serve the newest version

## Things to think about
* Consider if the domain model and the database model should be separated ? Especially when Quartz.Net data model takes over a simplified version seems to be nice for the domain
* Can the webapi be made into executable framwork using plugins for controllers and model ? A form of dynamic controller serving for plugins microfrontend style ?
* JobSchedule.JobType with its Type type is clashing with the naming used in RuntimePluggableClassFactory as it can be different that the class name. Should the RuntimePluggableClassFactory be redone to use the Type type?
* Could (MediatR)[https://www.kiltandcode.com/2021/02/15/using-mediatr-request-handlers-in-aspnet-core-to-decouple-code/] be used to generalize dependency handling in the individual jobs as the context
