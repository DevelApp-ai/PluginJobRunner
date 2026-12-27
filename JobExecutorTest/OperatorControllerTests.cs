using JobExecutorModel;
using JobRunner.Operator;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace JobExecutorTest
{
    public sealed class OperatorControllerTests
    {
        [Fact]
        public async Task Overview_PreservesDegradedHealthAndEvidence()
        {
            using var context = CreateContext();
            using var provider = HealthProvider(builder => builder
                .AddCheck(
                    "Live",
                    () => HealthCheckResult.Healthy("live ok"),
                    tags: new[] { "live" })
                .AddCheck(
                    "Ready",
                    () => HealthCheckResult.Degraded(
                        "database degraded",
                        new InvalidOperationException("degraded detail"),
                        new Dictionary<string, object> { ["attempt"] = 2 }),
                    tags: new[] { "ready" }));
            var controller = CreateController(context, provider);

            var response = OkValue(await controller.GetOverview(CancellationToken.None));

            Assert.Equal(HealthStatus.Degraded, response.Aggregate.Status);
            Assert.Equal(HealthStatus.Healthy, response.Liveness.Status);
            Assert.Equal(HealthStatus.Degraded, response.Readiness.Status);
            Assert.Equal(2, response.Aggregate.Entries.Count);

            var ready = response.Readiness.Entries.Single();
            Assert.Equal("Ready", ready.Name);
            Assert.Equal(HealthStatus.Degraded, ready.Status);
            Assert.Equal("database degraded", ready.Description);
            Assert.Contains("ready", ready.Tags);
            Assert.Equal(2, Assert.IsType<int>(ready.Data["attempt"]));
            var exception = Assert.IsType<OperatorExceptionEvidence>(ready.Exception);
            Assert.Equal(typeof(InvalidOperationException).FullName, exception.Type);
            Assert.Equal("degraded detail", exception.Message);
        }

        [Fact]
        public async Task Overview_EmptyGroupIsDegradedWithExplanation()
        {
            using var context = CreateContext();
            using var provider = HealthProvider(builder => builder.AddCheck(
                "Live",
                () => HealthCheckResult.Healthy(),
                tags: new[] { "live" }));
            var controller = CreateController(context, provider);

            var response = OkValue(await controller.GetOverview(CancellationToken.None));

            Assert.Equal(HealthStatus.Healthy, response.Aggregate.Status);
            Assert.Equal(HealthStatus.Degraded, response.Readiness.Status);
            Assert.Empty(response.Readiness.Entries);
            Assert.Contains("No health checks", response.Readiness.Description);
        }

        [Fact]
        public async Task Jobs_PageIsDeterministicAndDetailAloneContainsJobData()
        {
            using var context = CreateContext();
            using var provider = HealthProvider();
            var controller = CreateController(context, provider);
            var firstTime = new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);
            var tiedTime = new DateTime(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);
            context.Job.AddRange(
                CreateJob(1, firstTime, "one"),
                CreateJob(2, tiedTime, "two"),
                CreateJob(3, tiedTime, "three"));
            await context.SaveChangesAsync();

            var firstPage = OkValue(await controller.GetJobs(
                page: 1,
                pageSize: 2,
                cancellationToken: CancellationToken.None));
            var secondPage = OkValue(await controller.GetJobs(
                page: 2,
                pageSize: 2,
                cancellationToken: CancellationToken.None));

            Assert.Equal(new[] { 3, 2 }, firstPage.Items.Select(item => item.JobId).ToArray());
            Assert.Equal(new[] { 1 }, secondPage.Items.Select(item => item.JobId).ToArray());
            Assert.Equal(3, firstPage.TotalCount);
            Assert.Equal(2, firstPage.TotalPages);
            Assert.False(firstPage.HasPrevious);
            Assert.True(firstPage.HasNext);
            Assert.True(secondPage.HasPrevious);
            Assert.False(secondPage.HasNext);

            var item = firstPage.Items[0];
            Assert.Equal(tiedTime, item.Enqueued);
            Assert.Equal(TimeSpan.FromSeconds(3), item.JobExecutionDuration);
            Assert.Equal(JobStatus.Success, item.JobStatus);
            Assert.Equal("executor-three", item.JobExecutor);
            Assert.Equal("message-three", item.JobExecutionMessage);
            Assert.Equal("correlation-three", item.CorrelationId);
            Assert.Equal("emitter-three", item.EmittedBy);
            Assert.Equal("trigger-three", item.TriggerId);
            Assert.Equal("0 * * * * ?", item.TriggerExpression);
            Assert.Equal(tiedTime.AddDays(1).AddMinutes(3), item.NextFireAtUtc);
            Assert.Equal(tiedTime.AddMinutes(1), item.LastOutcomeAtUtc);
            Assert.Null(typeof(OperatorJobListItem).GetProperty("JobData"));

            var detail = OkValue(await controller.GetJob(3, CancellationToken.None));
            Assert.Equal("payload-three", detail.JobData);
            Assert.Equal("message-three", detail.JobExecutionMessage);
            Assert.Equal("correlation-three", detail.CorrelationId);
        }

        [Fact]
        public async Task Jobs_ExactFiltersReturnOnlyMatchingRows()
        {
            using var context = CreateContext();
            using var provider = HealthProvider();
            var controller = CreateController(context, provider);
            var enqueued = new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);
            context.Job.AddRange(
                CreateJob(1, enqueued, "one"),
                CreateJob(2, enqueued.AddMinutes(1), "two"));
            await context.SaveChangesAsync();

            Assert.Equal(2, OkValue(await controller.GetJobs(
                correlationId: "correlation-two",
                cancellationToken: CancellationToken.None)).Items.Single().JobId);
            Assert.Equal(1, OkValue(await controller.GetJobs(
                triggerId: "trigger-one",
                cancellationToken: CancellationToken.None)).Items.Single().JobId);
            Assert.Equal(2, OkValue(await controller.GetJobs(
                emittedBy: "emitter-two",
                cancellationToken: CancellationToken.None)).Items.Single().JobId);
            Assert.Equal(1, OkValue(await controller.GetJobs(
                executor: "executor-one",
                cancellationToken: CancellationToken.None)).Items.Single().JobId);
            Assert.Empty(OkValue(await controller.GetJobs(
                correlationId: "missing",
                cancellationToken: CancellationToken.None)).Items);
        }

        [Fact]
        public async Task Jobs_JobStatusFilterReturnsOnlyMatchingRows()
        {
            using var context = CreateContext();
            using var provider = HealthProvider();
            var controller = CreateController(context, provider);
            var enqueued = new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);
            var first = CreateJob(1, enqueued, "one");
            var second = CreateJob(2, enqueued.AddMinutes(1), "two");
            second.JobStatus = JobStatus.Failed;
            context.Job.AddRange(first, second);
            await context.SaveChangesAsync();

            var failed = OkValue(await controller.GetJobs(
                jobStatus: JobStatus.Failed,
                cancellationToken: CancellationToken.None));
            var pending = OkValue(await controller.GetJobs(
                jobStatus: JobStatus.Pending,
                cancellationToken: CancellationToken.None));

            Assert.Equal(2, failed.Items.Single().JobId);
            Assert.Equal(JobStatus.Failed, failed.Items.Single().JobStatus);
            Assert.Equal(1, failed.TotalCount);
            Assert.Empty(pending.Items);
        }

        [Fact]
        public async Task Jobs_InvalidPagingAndFiltersReturnBadRequest()
        {
            using var context = CreateContext();
            using var provider = HealthProvider();
            var controller = CreateController(context, provider);

            ExpectBadRequest(await controller.GetJobs(page: 0, cancellationToken: CancellationToken.None));
            ExpectBadRequest(await controller.GetJobs(page: 1_000_001, cancellationToken: CancellationToken.None));
            ExpectBadRequest(await controller.GetJobs(pageSize: 0, cancellationToken: CancellationToken.None));
            ExpectBadRequest(await controller.GetJobs(pageSize: 201, cancellationToken: CancellationToken.None));
            ExpectBadRequest(await controller.GetJobs(correlationId: " ", cancellationToken: CancellationToken.None));
            ExpectBadRequest(await controller.GetJobs(triggerId: new string('x', 451), cancellationToken: CancellationToken.None));
            ExpectBadRequest(await controller.GetJobs(emittedBy: new string('x', 257), cancellationToken: CancellationToken.None));
            ExpectBadRequest(await controller.GetJobs(executor: new string('x', 257), cancellationToken: CancellationToken.None));
            ExpectBadRequest(await controller.GetJobs(jobStatus: (JobStatus)999, cancellationToken: CancellationToken.None));
        }

        [Fact]
        public async Task JobDetail_InvalidIdIs400AndMissingIdIs404()
        {
            using var context = CreateContext();
            using var provider = HealthProvider();
            var controller = CreateController(context, provider);

            var invalid = await controller.GetJob(0, CancellationToken.None);
            var missing = await controller.GetJob(999, CancellationToken.None);

            Assert.IsType<BadRequestObjectResult>(invalid.Result);
            Assert.IsType<NotFoundResult>(missing.Result);
        }

        [Theory]
        [InlineData(JobStatus.Pending)]
        [InlineData(JobStatus.Running)]
        [InlineData(JobStatus.Success)]
        [InlineData(JobStatus.Failed)]
        public async Task JobDetail_PreservesStoredStatusAndScheduleEvidence(JobStatus storedStatus)
        {
            using var context = CreateContext();
            using var provider = HealthProvider();
            var controller = CreateController(context, provider);
            var enqueued = new DateTime(2026, 12, 27, 8, 0, 0, DateTimeKind.Utc);
            var stored = CreateJob(7, enqueued, "status");
            stored.JobStatus = storedStatus;
            context.Job.Add(stored);
            await context.SaveChangesAsync();

            var detail = OkValue(await controller.GetJob(7, CancellationToken.None));

            Assert.Equal(storedStatus, detail.JobStatus);
            Assert.Equal("correlation-status", detail.CorrelationId);
            Assert.Equal("emitter-status", detail.EmittedBy);
            Assert.Equal("trigger-status", detail.TriggerId);
            Assert.Equal("0 * * * * ?", detail.TriggerExpression);
            Assert.Equal(enqueued.AddDays(1).AddMinutes(7), detail.NextFireAtUtc);
            Assert.Equal(enqueued.AddMinutes(1), detail.LastOutcomeAtUtc);
            Assert.Equal("message-status", detail.JobExecutionMessage);
        }

        [Fact]
        public void Controller_HasNoMutationRoutes()
        {
            var mutationAttributes = typeof(OperatorController)
                .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .SelectMany(method => method.GetCustomAttributes())
                .Where(attribute =>
                    attribute is HttpPostAttribute ||
                    attribute is HttpPutAttribute ||
                    attribute is HttpPatchAttribute ||
                    attribute is HttpDeleteAttribute);

            Assert.Empty(mutationAttributes);
        }

        private static JobDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<JobDbContext>()
                .UseInMemoryDatabase("operator-" + Guid.NewGuid().ToString("N"))
                .Options;
            return new JobDbContext(options);
        }

        private static ServiceProvider HealthProvider(
            Action<IHealthChecksBuilder>? configure = null)
        {
            var services = new ServiceCollection();
            services.AddLogging();
            var builder = services.AddHealthChecks();
            configure?.Invoke(builder);
            return services.BuildServiceProvider();
        }

        private static OperatorController CreateController(
            JobDbContext context,
            IServiceProvider provider)
        {
            return new OperatorController(
                context,
                provider.GetRequiredService<HealthCheckService>(),
                provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>());
        }

        private static Job CreateJob(int id, DateTime enqueued, string suffix)
        {
            return new Job
            {
                JobId = id,
                Enqueued = enqueued,
                JobExecutionDuration = TimeSpan.FromSeconds(id),
                JobStatus = JobStatus.Success,
                JobExecutor = "executor-" + suffix,
                JobData = "payload-" + suffix,
                JobExecutionMessage = "message-" + suffix,
                CorrelationId = "correlation-" + suffix,
                EmittedBy = "emitter-" + suffix,
                TriggerId = "trigger-" + suffix,
                TriggerExpression = "0 * * * * ?",
                NextFireAtUtc = enqueued.AddDays(1).AddMinutes(id),
                LastOutcomeAtUtc = enqueued.AddMinutes(1)
            };
        }

        private static T OkValue<T>(ActionResult<T> response)
        {
            var ok = Assert.IsType<OkObjectResult>(response.Result);
            return Assert.IsType<T>(ok.Value);
        }

        private static void ExpectBadRequest(ActionResult<OperatorJobPageResponse> response)
        {
            var badRequest = Assert.IsType<BadRequestObjectResult>(response.Result);
            var problem = Assert.IsType<ProblemDetails>(badRequest.Value);
            Assert.Equal(400, problem.Status);
        }
    }
}
