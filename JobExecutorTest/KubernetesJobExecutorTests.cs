using JobRunner.Kubernetes;
using k8s.Models;
using Moq;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;

namespace JobExecutorTest
{
    /// <summary>
    /// Contract tests for the Kubernetes job executor (PJR #19): deterministic
    /// job naming (idempotency after a workload move), dispatcher create/
    /// conflict semantics, and status observation mapping into the record.
    /// </summary>
    public class KubernetesJobExecutorTests
    {
        // --------------------------------------------------------------------
        // Deterministic batch/v1 Job naming
        // --------------------------------------------------------------------

        [Fact]
        public void JobNameFactory_SameFire_ProducesSameName()
        {
            var fire = new DateTimeOffset(2026, 11, 29, 12, 34, 56, TimeSpan.Zero);

            var first = KubernetesJobNameFactory.Create("pjr", "nightly-build", fire);
            var second = KubernetesJobNameFactory.Create("pjr", "nightly-build", fire);

            Assert.Equal(first, second);
        }

        [Fact]
        public void JobNameFactory_DifferentFireTime_ProducesDifferentName()
        {
            var fire = new DateTimeOffset(2026, 11, 29, 12, 34, 56, TimeSpan.Zero);
            var nextFire = fire.AddMinutes(1);

            Assert.NotEqual(
                KubernetesJobNameFactory.Create("pjr", "nightly-build", fire),
                KubernetesJobNameFactory.Create("pjr", "nightly-build", nextFire));
        }

        [Theory]
        [InlineData("", "trigger")]
        [InlineData("WORKLOAD", "trigger")]
        [InlineData("work load 42", "trigger")]
        public void JobNameFactory_ProducesRfc1123LabelCompliantNames(string workloadId, string triggerId)
        {
            var name = KubernetesJobNameFactory.Create(workloadId, triggerId, DateTimeOffset.UtcNow);

            Assert.NotEmpty(name);
            Assert.True(name.Length <= 63, $"name too long: {name}");
            Assert.Matches("^[a-z0-9]([-a-z0-9]*[a-z0-9])?$", name);
        }

        [Fact]
        public void JobNameFactory_TruncatesVeryLongInputsButKeepsUniquenessSuffix()
        {
            var longWorkload = new string('w', 40);
            var longTrigger = new string('t', 40);
            var fire = new DateTimeOffset(2026, 11, 29, 12, 34, 56, TimeSpan.Zero);

            var name = KubernetesJobNameFactory.Create(longWorkload, longTrigger, fire);

            Assert.True(name.Length <= 63);
            Assert.EndsWith("20261129123456", name);
        }

        // --------------------------------------------------------------------
        // Dispatcher: idempotent create
        // --------------------------------------------------------------------

        private static KubernetesJobExecutorOptions DefaultOptions() => new KubernetesJobExecutorOptions
        {
            Enabled = true,
            WorkloadId = "pjr",
            Image = "ghcr.io/develapp-ai/example:latest"
        };

        private static KubernetesJobSubmission DefaultSubmission(DateTimeOffset fire) => new KubernetesJobSubmission
        {
            WorkloadId = "pjr",
            TriggerId = "nightly-build",
            CorrelationId = "corr-1",
            ScheduledFireTimeUtc = fire
        };

        [Fact]
        public async Task Dispatcher_NewFire_CreatesJob()
        {
            var cluster = new Mock<IKubernetesCluster>();
            var created = new V1Job { Metadata = new V1ObjectMeta(name: "some-job", uid: "uid-1") };
            cluster.Setup(c => c.CreateJobAsync(It.IsAny<V1Job>(), "jobs-ns")).ReturnsAsync(created);

            var dispatcher = new KubernetesJobDispatcher(cluster.Object, DefaultOptions());
            var result = await dispatcher.EnsureCreatedAsync(
                DefaultSubmission(new DateTimeOffset(2026, 11, 29, 12, 34, 56, TimeSpan.Zero)), "jobs-ns");

            Assert.True(result.CreatedNew);
            Assert.Equal("uid-1", result.JobUid);
            cluster.Verify(c => c.CreateJobAsync(It.Is<V1Job>(j =>
                j.Metadata.Name == result.JobName &&
                j.Metadata.Labels[KubernetesJobDispatcher.ManagedByLabel] == KubernetesJobDispatcher.ManagedByValue &&
                j.Metadata.Labels[KubernetesJobDispatcher.CorrelationLabelPrefix] == "corr-1"), "jobs-ns"), Times.Once);
        }

        [Fact]
        public async Task Dispatcher_ExistingJob_IsIdempotentNotADoubleFire()
        {
            var cluster = new Mock<IKubernetesCluster>();
            var existing = new V1Job { Metadata = new V1ObjectMeta(name: "some-job", uid: "uid-1") };
            cluster.Setup(c => c.CreateJobAsync(It.IsAny<V1Job>(), It.IsAny<string>()))
                .ThrowsAsync(new InvalidOperationException("409 Conflict: jobs already exists"));
            cluster.Setup(c => c.ReadJobAsync(It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync(existing);

            var dispatcher = new KubernetesJobDispatcher(cluster.Object, DefaultOptions());
            var result = await dispatcher.EnsureCreatedAsync(
                DefaultSubmission(new DateTimeOffset(2026, 11, 29, 12, 34, 56, TimeSpan.Zero)), "jobs-ns");

            Assert.False(result.CreatedNew);
            Assert.Equal("uid-1", result.JobUid);
            Assert.Equal(existing.Metadata.Name, "some-job");
        }

        [Fact]
        public async Task Dispatcher_CreateFailsAndJobMissing_PropagatesError()
        {
            var cluster = new Mock<IKubernetesCluster>();
            cluster.Setup(c => c.CreateJobAsync(It.IsAny<V1Job>(), It.IsAny<string>()))
                .ThrowsAsync(new InvalidOperationException("403 Forbidden"));
            cluster.Setup(c => c.ReadJobAsync(It.IsAny<string>(), It.IsAny<string>()))
                .ReturnsAsync((V1Job?)null);

            var dispatcher = new KubernetesJobDispatcher(cluster.Object, DefaultOptions());

            await Assert.ThrowsAsync<InvalidOperationException>(() => dispatcher.EnsureCreatedAsync(
                DefaultSubmission(new DateTimeOffset(2026, 11, 29, 12, 34, 56, TimeSpan.Zero)), "jobs-ns"));
        }

        // --------------------------------------------------------------------
        // Dispatcher: status observation mapping
        // --------------------------------------------------------------------

        private static V1Job JobWithStatus(V1JobStatus status, string name = "job-1") =>
            new V1Job { Metadata = new V1ObjectMeta(name: name), Status = status };

        [Fact]
        public async Task Observe_RunningJob_MapsActiveWithRestarts()
        {
            var cluster = new Mock<IKubernetesCluster>();
            cluster.Setup(c => c.ReadJobAsync("job-1", "jobs-ns")).ReturnsAsync(JobWithStatus(new V1JobStatus
            {
                Active = 1,
                Conditions = new List<V1JobCondition>()
            }));
            cluster.Setup(c => c.ListPodsAsync("jobs-ns", "job-name=job-1")).ReturnsAsync(new V1PodList
            {
                Items = new List<V1Pod>
                {
                    new V1Pod { Status = new V1PodStatus { ContainerStatuses = new List<V1ContainerStatus>
                        { new V1ContainerStatus { RestartCount = 2 } } } },
                    new V1Pod { Status = new V1PodStatus { ContainerStatuses = new List<V1ContainerStatus>
                        { new V1ContainerStatus { RestartCount = 1 } } } }
                }
            });

            var dispatcher = new KubernetesJobDispatcher(cluster.Object, DefaultOptions());
            var observation = await dispatcher.ObserveAsync("job-1", "jobs-ns");

            Assert.True(observation.Active);
            Assert.False(observation.Terminal);
            Assert.Equal(3, observation.TotalContainerRestarts);
        }

        [Fact]
        public async Task Observe_CompleteJob_MapsTerminalSuccessWithReason()
        {
            var cluster = new Mock<IKubernetesCluster>();
            cluster.Setup(c => c.ReadJobAsync("job-1", "jobs-ns")).ReturnsAsync(JobWithStatus(new V1JobStatus
            {
                Succeeded = 1,
                CompletionTime = new DateTime(2026, 11, 29, 12, 40, 0, DateTimeKind.Utc),
                Conditions = new List<V1JobCondition>
                {
                    new V1JobCondition { Type = "Complete", Status = "True", Reason = null }
                }
            }));

            var dispatcher = new KubernetesJobDispatcher(cluster.Object, DefaultOptions());
            var observation = await dispatcher.ObserveAsync("job-1", "jobs-ns");

            Assert.True(observation.Terminal);
            Assert.True(observation.SucceededTerminal);
            Assert.Equal(1, observation.Succeeded);
            Assert.NotNull(observation.CompletionTimeUtc);
        }

        [Fact]
        public async Task Observe_FailedJob_MapsTerminalFailureWithReasonAndMessage()
        {
            var cluster = new Mock<IKubernetesCluster>();
            cluster.Setup(c => c.ReadJobAsync("job-1", "jobs-ns")).ReturnsAsync(JobWithStatus(new V1JobStatus
            {
                Failed = 3,
                Conditions = new List<V1JobCondition>
                {
                    new V1JobCondition { Type = "Failed", Status = "True", Reason = "BackoffLimitExceeded", Message = "Job has reached the specified backoff limit" }
                }
            }));

            var dispatcher = new KubernetesJobDispatcher(cluster.Object, DefaultOptions());
            var observation = await dispatcher.ObserveAsync("job-1", "jobs-ns");

            Assert.True(observation.Terminal);
            Assert.False(observation.SucceededTerminal);
            Assert.Equal(3, observation.Failed);
            Assert.Equal("BackoffLimitExceeded", observation.TerminalReason);
            Assert.Equal("Job has reached the specified backoff limit", observation.TerminalMessage);
        }

        [Fact]
        public async Task Observe_MissingJob_ThrowsForMonitorResolution()
        {
            var cluster = new Mock<IKubernetesCluster>();
            cluster.Setup(c => c.ReadJobAsync("job-1", "jobs-ns")).ReturnsAsync((V1Job?)null);

            var dispatcher = new KubernetesJobDispatcher(cluster.Object, DefaultOptions());

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                dispatcher.ObserveAsync("job-1", "jobs-ns"));
            Assert.Contains("not found", ex.Message);
        }

        // --------------------------------------------------------------------
        // Record store message contract
        // --------------------------------------------------------------------

        [Fact]
        public void RecordStore_ExtractJobName_RoundTripsTheMarkerMessage()
        {
            var job = new JobExecutorModel.Job
            {
                JobExecutionMessage = KubernetesJobRecordStore.MessageMarker +
                "name=pjr-nightly-20261129123456;reason=BackoffLimitExceeded;restarts=2"
            };

            Assert.Equal("pjr-nightly-20261129123456", KubernetesJobRecordStore.ExtractJobName(job));
        }

        [Fact]
        public void RecordStore_ExtractJobName_IgnoresForeignMessages()
        {
            var job = new JobExecutorModel.Job { JobExecutionMessage = "some other message" };

            Assert.Null(KubernetesJobRecordStore.ExtractJobName(job));
        }
    }
}
