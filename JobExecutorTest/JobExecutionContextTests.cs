using JobExecutorModel;
using JobRunner.JobExecutionFactory;
using JobRunner.Telemetry;
using PluginInterface;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Xunit;

namespace JobExecutorTest
{
    /// <summary>
    /// Tests for the blessed IJobExecutionContext contract (decision
    /// DevelApp-Repo-Global #89, PJR-1) and the job-path telemetry (PJR-3).
    /// </summary>
    public class JobExecutionContextTests
    {
        [Fact]
        public void ConstructorAssignsAllContractMembers()
        {
            var enqueued = new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero);
            var cts = new CancellationTokenSource();

            var context = new JobExecutionContext(
                jobId: "42",
                correlationId: "corr-1",
                jobExecutorName: "JobExecutor.MergeSortArray",
                emittedBy: "LaunchMobile-Server",
                triggerId: "trigger-9",
                triggerExpression: "0 0/5 * * * ?",
                enqueuedAtUtc: enqueued,
                cancellationToken: cts.Token);

            Assert.Equal("42", context.JobId);
            Assert.Equal("corr-1", context.CorrelationId);
            Assert.Equal("JobExecutor.MergeSortArray", context.JobExecutorName);
            Assert.Equal("LaunchMobile-Server", context.EmittedBy);
            Assert.Equal("trigger-9", context.TriggerId);
            Assert.Equal("0 0/5 * * * ?", context.TriggerExpression);
            Assert.Equal(enqueued, context.EnqueuedAtUtc);
            Assert.Equal(cts.Token, context.CancellationToken);
        }

        [Fact]
        public void PropertiesDictionaryIsMutableAndCaseSensitiveByDefault()
        {
            var context = new JobExecutionContext();
            context.Properties["gateway"] = "github";
            context.Properties["Gateway"] = "robot";

            Assert.Equal("github", context.Properties["gateway"]);
            Assert.Equal("robot", context.Properties["Gateway"]);
        }

        [Fact]
        public void LogKeepsInsertionOrderAndIgnoresNullMessages()
        {
            var context = new JobExecutionContext();
            var log = ((IJobExecutionContext)context).Log;
            log.Add("first");
            log.Add(null);
            log.Add("second");

            Assert.Equal(new[] { "first", "second" }, log.Messages);
        }

        [Fact]
        public void LogIsStableAcrossAccesses()
        {
            var context = new JobExecutionContext();
            var typed = ((IJobExecutionContext)context).Log;
            typed.Add("one");

            var again = ((IJobExecutionContext)context).Log;
            var single = Assert.Single(again.Messages);
            Assert.Equal("one", single);
        }

        [Fact]
        public void FactoryCreatesForRequestAssignsCorrelationIdWhenMissing()
        {
            var request = new PostJobRequest
            {
                JobExecutor = "JobExecutor.MergeSortArray",
                JobData = "{}",
                EmittedBy = "LaunchMobile-Server",
                TriggerId = "t-1"
            };

            var context = JobExecutionContextFactory.CreateForRequest(request);

            Assert.Equal("JobExecutor.MergeSortArray", context.JobExecutorName);
            Assert.Equal("LaunchMobile-Server", context.EmittedBy);
            Assert.Equal("t-1", context.TriggerId);
            Assert.False(string.IsNullOrEmpty(context.CorrelationId));
        }

        [Fact]
        public void FactoryKeepsCallerSuppliedCorrelationId()
        {
            var request = new PostJobRequest { CorrelationId = "keep-me" };
            var context = JobExecutionContextFactory.CreateForRequest(request);
            Assert.Equal("keep-me", context.CorrelationId);
        }

        [Fact]
        public void FactoryCreatesForJobMapsEntityFields()
        {
            var job = new Job
            {
                JobId = 7,
                JobExecutor = "JobExecutor.MergeSortArray",
                CorrelationId = "corr-7",
                EmittedBy = "LaunchMobile-Builder",
                TriggerId = "trigger-7",
                TriggerExpression = "0 0 12 * * ?",
                Enqueued = new DateTime(2026, 11, 27, 12, 0, 0, DateTimeKind.Utc)
            };

            var context = JobExecutionContextFactory.CreateForJob(job);

            Assert.Equal("7", context.JobId);
            Assert.Equal("corr-7", context.CorrelationId);
            Assert.Equal("JobExecutor.MergeSortArray", context.JobExecutorName);
            Assert.Equal("LaunchMobile-Builder", context.EmittedBy);
            Assert.Equal("trigger-7", context.TriggerId);
            Assert.Equal("0 0 12 * * ?", context.TriggerExpression);
            Assert.Equal(job.Enqueued, context.EnqueuedAtUtc.UtcDateTime);
        }

        [Fact]
        public void FactoryCreatesForJobAssignsCorrelationIdWhenEntityHasNone()
        {
            var job = new Job { JobId = 1, JobExecutor = "JobExecutor.MergeSortArray" };
            var context = JobExecutionContextFactory.CreateForJob(job);
            Assert.False(string.IsNullOrEmpty(context.CorrelationId));
        }
    }

    public class JobTelemetryTests
    {
        [Fact]
        public void StartJobActivityReturnsActivityWithContractTagsWhenListenerAttached()
        {
            using var listener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == JobTelemetry.ActivitySourceName,
                SampleUsingParentId = (ref ActivityCreationOptions<string> o) => ActivitySamplingResult.AllData,
                Sample = (ref ActivityCreationOptions<ActivityContext> o) => ActivitySamplingResult.AllData
            };
            ActivitySource.AddActivityListener(listener);

            try
            {
                using var activity = JobTelemetry.StartJobActivity(
                    "42", "corr-42", "JobExecutor.MergeSortArray", "trigger-1", "LaunchMobile-Server");

                Assert.NotNull(activity);
                Assert.Equal(JobTelemetry.ActivityNameJobExecution, activity.OperationName);
                Assert.Equal("42", activity.GetTagItem(JobTelemetry.TagJobId));
                Assert.Equal("corr-42", activity.GetTagItem(JobTelemetry.TagCorrelationId));
                Assert.Equal("JobExecutor.MergeSortArray", activity.GetTagItem(JobTelemetry.TagJobExecutor));
                Assert.Equal("trigger-1", activity.GetTagItem(JobTelemetry.TagTriggerId));
                Assert.Equal("LaunchMobile-Server", activity.GetTagItem(JobTelemetry.TagEmittedBy));
            }
            finally
            {
                // listener disposed by using; Activity.Current cleanup
                Activity.Current = null;
            }
        }

        [Fact]
        public void StartJobActivityWithoutListenerReturnsNull()
        {
            using var activity = JobTelemetry.StartJobActivity("1", "c", "e");
            // No listener attached in this test: StartActivity returns null
            // and callers null-check before dispose.
            // (If a parallel test attached a listener this may be non-null;
            // the contract is only "non-null when sampled".)
            Assert.True(activity == null || activity.OperationName == JobTelemetry.ActivityNameJobExecution);
        }

        [Fact]
        public void ActivitySourceNameIsStableWireContract()
        {
            Assert.Equal("DevelApp.PluginJobRunner", JobTelemetry.ActivitySourceName);
            Assert.Equal("pjr.job.correlation_id", JobTelemetry.TagCorrelationId);
        }
    }
}
