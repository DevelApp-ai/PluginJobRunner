using JobRunner.Operator;
using JobRunner.Quartz;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Quartz;
using JobSchedule = JobRunner.Quartz.JobSchedule;
using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace JobExecutorTest
{
    public sealed class OperatorScheduleControllerTests
    {
        [Fact]
        public async Task GetSchedules_CronTrigger_MapsActualMetadataAndDisplayTimeZone()
        {
            string jobType = typeof(SampleJob).FullName ?? typeof(SampleJob).Name;
            string triggerName = jobType + ".trigger";
            DateTimeOffset nextFire = new DateTimeOffset(2026, 12, 27, 14, 0, 0, TimeSpan.FromHours(2));
            DateTimeOffset previousFire = new DateTimeOffset(2026, 12, 27, 13, 55, 0, TimeSpan.FromHours(2));
            TimeZoneInfo displayZone = TimeZoneInfo.CreateCustomTimeZone(
                "Test/Fixed+01",
                TimeSpan.FromHours(1),
                "Test fixed +01",
                "Test fixed +01");

            Mock<ICronTrigger> trigger = new Mock<ICronTrigger>();
            SetupTriggerIdentity(trigger, triggerName);
            trigger.SetupGet(value => value.CronExpressionString).Returns("0 0/5 * * * ?");
            trigger.SetupGet(value => value.TimeZone).Returns(TimeZoneInfo.Utc);
            trigger.Setup(value => value.GetNextFireTimeUtc()).Returns((DateTimeOffset?)nextFire);
            trigger.Setup(value => value.GetPreviousFireTimeUtc()).Returns((DateTimeOffset?)previousFire);

            Mock<IScheduler> scheduler = new Mock<IScheduler>();
            SetupTriggerRead(scheduler, triggerName, trigger.Object);
            Mock<ISchedulerFactory> factory = CreateFactory(scheduler);
            OperatorScheduleController controller = new TestOperatorScheduleController(
                factory.Object,
                new[] { new JobSchedule(typeof(SampleJob), "registered-only cron") },
                displayZone);

            ActionResult<OperatorScheduleResponse> result = await controller.GetSchedules(
                displayZone.Id,
                CancellationToken.None);

            OperatorScheduleResponse response = OkValue(result);
            OperatorScheduleEvidence item = Assert.Single(response.Items);
            Assert.True(response.SchedulerStarted);
            Assert.Equal("Started", response.SchedulerStatus);
            Assert.Equal(displayZone.Id, response.DisplayTimeZone);
            Assert.Equal(1, response.RegisteredScheduleCount);
            Assert.Equal(jobType, item.JobType);
            Assert.Equal(triggerName, item.TriggerId);
            Assert.Equal("Ready", item.EvidenceStatus);
            Assert.Equal("ICronTrigger", item.TriggerType);
            Assert.Equal("0 0/5 * * * ?", item.CronExpression);
            Assert.Equal("registered-only cron", item.RegisteredCronExpression);
            Assert.Equal(TimeZoneInfo.Utc.Id, item.TriggerTimeZone);
            Assert.Equal(nextFire.ToUniversalTime(), item.NextFireAtUtc);
            Assert.Equal(
                TimeZoneInfo.ConvertTime(nextFire.ToUniversalTime(), displayZone),
                item.NextFireAtDisplay);
            Assert.Equal(previousFire.ToUniversalTime(), item.PreviousFireAtUtc);
            Assert.Null(item.LastOutcomeAtUtc);
            Assert.Contains("no ledger row", item.OutcomeEvidence, StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith("PROPOSED", item.EditingStatus, StringComparison.Ordinal);
        }

        [Fact]
        public async Task GetSchedules_SimpleTrigger_MapsIntervalAndRepeatCount()
        {
            string triggerName = (typeof(SampleJob).FullName ?? typeof(SampleJob).Name) + ".trigger";
            Mock<ISimpleTrigger> trigger = new Mock<ISimpleTrigger>();
            SetupTriggerIdentity(trigger, triggerName);
            trigger.SetupGet(value => value.RepeatInterval).Returns(TimeSpan.FromSeconds(5));
            trigger.SetupGet(value => value.RepeatCount).Returns(3);
            trigger.Setup(value => value.GetNextFireTimeUtc()).Returns((DateTimeOffset?)null);
            trigger.Setup(value => value.GetPreviousFireTimeUtc()).Returns((DateTimeOffset?)null);

            Mock<IScheduler> scheduler = new Mock<IScheduler>();
            SetupTriggerRead(scheduler, triggerName, trigger.Object);
            Mock<ISchedulerFactory> factory = CreateFactory(scheduler);
            OperatorScheduleController controller = new OperatorScheduleController(
                factory.Object,
                new[] { new JobSchedule(typeof(SampleJob), null) });

            OperatorScheduleResponse response = OkValue(await controller.GetSchedules(null, CancellationToken.None));
            OperatorScheduleEvidence item = Assert.Single(response.Items);

            Assert.Equal("Ready", item.EvidenceStatus);
            Assert.Equal("ISimpleTrigger", item.TriggerType);
            Assert.Equal(TimeSpan.FromSeconds(5), item.RepeatInterval);
            Assert.Equal(3, item.RepeatCount);
            Assert.Null(item.CronExpression);
            Assert.Null(item.NextFireAtUtc);
            Assert.Null(item.NextFireAtDisplay);
        }

        [Fact]
        public async Task GetSchedules_MissingTrigger_DoesNotSubstituteRegisteredCron()
        {
            string triggerName = (typeof(SampleJob).FullName ?? typeof(SampleJob).Name) + ".trigger";
            Mock<IScheduler> scheduler = new Mock<IScheduler>();
            SetupTriggerRead(scheduler, triggerName, null);
            Mock<ISchedulerFactory> factory = CreateFactory(scheduler);
            OperatorScheduleController controller = new OperatorScheduleController(
                factory.Object,
                new[] { new JobSchedule(typeof(SampleJob), "registered-only cron") });

            OperatorScheduleResponse response = OkValue(await controller.GetSchedules(null, CancellationToken.None));
            OperatorScheduleEvidence item = Assert.Single(response.Items);

            Assert.Equal("Degraded", response.SchedulerStatus);
            Assert.Equal("Missing", item.EvidenceStatus);
            Assert.Equal("registered-only cron", item.RegisteredCronExpression);
            Assert.Null(item.CronExpression);
            Assert.Null(item.NextFireAtUtc);
            Assert.Null(item.LastOutcomeAtUtc);
            Assert.Contains("not substituted", item.EvidenceMessage, StringComparison.Ordinal);
        }

        [Fact]
        public async Task GetSchedules_UnknownTriggerType_RemainsUnknown()
        {
            string triggerName = (typeof(SampleJob).FullName ?? typeof(SampleJob).Name) + ".trigger";
            Mock<ITrigger> trigger = new Mock<ITrigger>();
            SetupTriggerIdentity(trigger, triggerName);
            trigger.Setup(value => value.GetNextFireTimeUtc()).Returns((DateTimeOffset?)null);
            trigger.Setup(value => value.GetPreviousFireTimeUtc()).Returns((DateTimeOffset?)null);

            Mock<IScheduler> scheduler = new Mock<IScheduler>();
            SetupTriggerRead(scheduler, triggerName, trigger.Object);
            Mock<ISchedulerFactory> factory = CreateFactory(scheduler);
            OperatorScheduleController controller = new OperatorScheduleController(
                factory.Object,
                new[] { new JobSchedule(typeof(SampleJob), null) });

            OperatorScheduleResponse response = OkValue(await controller.GetSchedules(null, CancellationToken.None));
            OperatorScheduleEvidence item = Assert.Single(response.Items);

            Assert.Equal("Degraded", response.SchedulerStatus);
            Assert.Equal("Unknown", item.EvidenceStatus);
            Assert.Contains("not mapped", item.EvidenceMessage, StringComparison.Ordinal);
            Assert.Null(item.CronExpression);
            Assert.Null(item.RepeatInterval);
        }

        [Fact]
        public async Task GetSchedules_SchedulerFailure_ReturnsUnavailableEvidence()
        {
            Mock<ISchedulerFactory> factory = new Mock<ISchedulerFactory>();
            factory.Setup(value => value.GetScheduler(It.IsAny<CancellationToken>()))
                .Returns(Task.FromException<IScheduler>(new InvalidOperationException("scheduler unavailable")));
            OperatorScheduleController controller = new OperatorScheduleController(
                factory.Object,
                new[] { new JobSchedule(typeof(HelloWorldJob), "0/5 * * * * ?") });

            OperatorScheduleResponse response = OkValue(await controller.GetSchedules(null, CancellationToken.None));
            OperatorScheduleEvidence item = Assert.Single(response.Items);

            Assert.False(response.SchedulerStarted);
            Assert.Equal("Unavailable", response.SchedulerStatus);
            Assert.Contains("scheduler unavailable", response.SchedulerMessage, StringComparison.Ordinal);
            Assert.Equal("Unavailable", item.EvidenceStatus);
            Assert.Null(item.NextFireAtUtc);
            Assert.Null(item.LastOutcomeAtUtc);
            Assert.StartsWith("LOGGING ONLY", item.ExecutionEvidence, StringComparison.Ordinal);
            Assert.Contains("does not create a Job ledger execution", item.ExecutionEvidence, StringComparison.Ordinal);
        }

        [Fact]
        public async Task GetSchedules_TriggerReadFailure_IsIsolatedToThatRegistration()
        {
            string triggerName = (typeof(SampleJob).FullName ?? typeof(SampleJob).Name) + ".trigger";
            Mock<IScheduler> scheduler = new Mock<IScheduler>();
            scheduler.Setup(value => value.GetTrigger(
                    It.Is<TriggerKey>(key => key.Name == triggerName),
                    It.IsAny<CancellationToken>()))
                .Returns(Task.FromException<ITrigger?>(new InvalidOperationException("trigger read failed")));
            Mock<ISchedulerFactory> factory = CreateFactory(scheduler);
            OperatorScheduleController controller = new OperatorScheduleController(
                factory.Object,
                new[] { new JobSchedule(typeof(SampleJob), null) });

            OperatorScheduleResponse response = OkValue(await controller.GetSchedules(null, CancellationToken.None));
            OperatorScheduleEvidence item = Assert.Single(response.Items);

            Assert.Equal("Degraded", response.SchedulerStatus);
            Assert.Equal("Unavailable", item.EvidenceStatus);
            Assert.Contains("trigger read failed", item.EvidenceMessage, StringComparison.Ordinal);
            Assert.Null(item.NextFireAtUtc);
            Assert.Null(item.LastOutcomeAtUtc);
        }

        [Fact]
        public async Task GetSchedules_InvalidTimeZone_ReturnsBadRequestWithoutSchedulerAccess()
        {
            Mock<ISchedulerFactory> factory = new Mock<ISchedulerFactory>(MockBehavior.Strict);
            OperatorScheduleController controller = new OperatorScheduleController(
                factory.Object,
                Array.Empty<JobSchedule>());

            ActionResult<OperatorScheduleResponse> result = await controller.GetSchedules(
                "Not/AReal_Zone",
                CancellationToken.None);

            BadRequestObjectResult badRequest = Assert.IsType<BadRequestObjectResult>(result.Result);
            ProblemDetails problem = Assert.IsType<ProblemDetails>(badRequest.Value);
            Assert.Equal(400, problem.Status);
            Assert.Contains("displayTimeZone", problem.Detail, StringComparison.Ordinal);
            factory.Verify(
                value => value.GetScheduler(It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Fact]
        public void OperatorScheduleController_ExposesOnlyTheReadRoute()
        {
            MethodInfo[] methods = typeof(OperatorScheduleController)
                .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly);
            MethodInfo method = Assert.Single(methods);
            HttpGetAttribute? get = method.GetCustomAttribute<HttpGetAttribute>();

            Assert.NotNull(get);
            Assert.Equal("schedules", get!.Template);
            Assert.DoesNotContain(methods, candidate => candidate.GetCustomAttributes().Any(attribute =>
                attribute is HttpPostAttribute ||
                attribute is HttpPutAttribute ||
                attribute is HttpPatchAttribute ||
                attribute is HttpDeleteAttribute));
            Assert.Null(typeof(OperatorScheduleEvidence).GetProperty("JobData"));
            Assert.Null(typeof(OperatorScheduleEvidence).GetProperty("JobId"));
        }

        private static Mock<ISchedulerFactory> CreateFactory(Mock<IScheduler> scheduler)
        {
            scheduler.SetupGet(value => value.IsStarted).Returns(true);
            Mock<ISchedulerFactory> factory = new Mock<ISchedulerFactory>();
            factory.Setup(value => value.GetScheduler(It.IsAny<CancellationToken>()))
                .ReturnsAsync(scheduler.Object);
            return factory;
        }

        private static void SetupTriggerIdentity<T>(Mock<T> trigger, string triggerName)
            where T : class, ITrigger
        {
            trigger.SetupGet(value => value.Key).Returns(new TriggerKey(triggerName));
        }

        private static void SetupTriggerRead(
            Mock<IScheduler> scheduler,
            string triggerName,
            ITrigger? trigger)
        {
            scheduler.Setup(value => value.GetTrigger(
                    It.Is<TriggerKey>(key => key.Name == triggerName),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(trigger);
        }

        private static OperatorScheduleResponse OkValue(ActionResult<OperatorScheduleResponse> result)
        {
            OkObjectResult ok = Assert.IsType<OkObjectResult>(result.Result);
            return Assert.IsType<OperatorScheduleResponse>(ok.Value);
        }

        private sealed class TestOperatorScheduleController : OperatorScheduleController
        {
            private readonly TimeZoneInfo _displayZone;

            public TestOperatorScheduleController(
                ISchedulerFactory schedulerFactory,
                JobSchedule[] jobSchedules,
                TimeZoneInfo displayZone)
                : base(schedulerFactory, jobSchedules)
            {
                _displayZone = displayZone;
            }

            protected override TimeZoneInfo ResolveDisplayTimeZone(string displayTimeZone)
            {
                return string.Equals(displayTimeZone, _displayZone.Id, StringComparison.Ordinal)
                    ? _displayZone
                    : base.ResolveDisplayTimeZone(displayTimeZone);
            }
        }

        private sealed class SampleJob
        {
        }
    }
}
