using JobExecutorModel;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace JobRunner.Kubernetes
{
    /// <summary>
    /// Persistence for the Kubernetes job executor against the shared job
    /// record (PJR #19 / decision #89): one portable job record = one Job row.
    /// The batch/v1 Job name and every status observation land in
    /// JobExecutionMessage, so status, restarts and terminal reasons stay
    /// observable after a workload move between clusters.
    /// </summary>
    public class KubernetesJobRecordStore
    {
        /// <summary>
        /// Message marker so the monitor only picks up rows owned by this
        /// executor ("k8s-job:name=<jobName>;...").
        /// </summary>
        public const string MessageMarker = "k8s-job:";

        private readonly JobDbContext _dbContext;

        public KubernetesJobRecordStore(JobDbContext dbContext)
        {
            _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        }

        /// <summary>
        /// Persist the fire: a Job row carrying the shared-contract metadata and
        /// the created batch/v1 Job identity. Called for both new fires
        /// (CreatedNew=true) and idempotent re-schedules (CreatedNew=false) so a
        /// moved workload keeps one coherent record.
        /// </summary>
        public async Task<Job> RecordEmitAsync(KubernetesJobSubmission submission, KubernetesJobCreateResult createResult)
        {
            var job = new Job
            {
                JobStatus = JobStatus.Pending,
                JobExecutor = submission.JobExecutorName ?? "kubernetes-workload",
                JobData = submission.JobData,
                CorrelationId = submission.CorrelationId,
                EmittedBy = submission.EmittedBy,
                TriggerId = submission.TriggerId,
                TriggerExpression = submission.TriggerExpression,
                NextFireAtUtc = submission.NextFireAtUtc?.UtcDateTime,
                Enqueued = DateTime.UtcNow,
                JobExecutionMessage = $"{MessageMarker}name={createResult.JobName};createdNew={createResult.CreatedNew}"
            };

            _dbContext.Job.Add(job);
            await _dbContext.SaveChangesAsync();
            return job;
        }

        /// <summary>
        /// In-flight rows owned by this executor: Pending or Running, k8s marker
        /// in the message. Rows whose batch/v1 Job disappeared (e.g. TTL-GC'd
        /// before observation, or emitted on another cluster) are resolved by
        /// the monitor.
        /// </summary>
        public async Task<List<Job>> GetInFlightAsync()
        {
            return await _dbContext.Job
                .Where(j => (j.JobStatus == JobStatus.Pending || j.JobStatus == JobStatus.Running)
                            && j.JobExecutionMessage != null
                            && j.JobExecutionMessage.StartsWith(MessageMarker))
                .ToListAsync();
        }

        /// <summary>
        /// Apply an observation to a row: status, duration and a message that
        /// keeps the terminal reason, message and restart count visible.
        /// </summary>
        public async Task ApplyObservationAsync(Job job, KubernetesJobObservation observation)
        {
            job.JobStatus = observation.Terminal
                ? (observation.SucceededTerminal ? JobStatus.Success : JobStatus.Failed)
                : (observation.Active ? JobStatus.Running : job.JobStatus);

            if (observation.Terminal || observation.Active)
            {
                job.LastOutcomeAtUtc = DateTime.UtcNow;
                job.JobExecutionDuration = observation.CompletionTimeUtc.HasValue
                    ? (observation.CompletionTimeUtc.Value - job.Enqueued)
                    : (DateTime.UtcNow - job.Enqueued);
            }

            var reason = string.IsNullOrEmpty(observation.TerminalReason) ? "" : $";reason={observation.TerminalReason}";
            var message = observation.TerminalMessage == null ? "" : $";terminal-message={observation.TerminalMessage}";
            var restarts = observation.TotalContainerRestarts > 0 ? $";restarts={observation.TotalContainerRestarts}" : "";
            job.JobExecutionMessage = $"{MessageMarker}name={observation.JobName}{reason}{message}{restarts}";

            await _dbContext.SaveChangesAsync();
        }

        /// <summary>
        /// Resolve a row whose batch/v1 Job can no longer be found on the target
        /// cluster (deleted before terminal observation). The record keeps the
        /// last observation instead of blocking the monitor forever.
        /// </summary>
        public async Task MarkMissingAsync(Job job)
        {
            job.LastOutcomeAtUtc = DateTime.UtcNow;
            job.JobExecutionMessage = $"{MessageMarker}name={ExtractJobName(job)};missing=true";
            await _dbContext.SaveChangesAsync();
        }

        /// <summary>
        /// Extract the batch/v1 Job name from a row's message marker.
        /// </summary>
        public static string? ExtractJobName(Job job)
        {
            var message = job.JobExecutionMessage;
            if (string.IsNullOrEmpty(message) || !message.StartsWith(MessageMarker))
            {
                return null;
            }

            var withoutMarker = message.Substring(MessageMarker.Length);
            foreach (var part in withoutMarker.Split(';'))
            {
                if (part.StartsWith("name=", StringComparison.Ordinal))
                {
                    return part.Substring("name=".Length);
                }
            }

            return null;
        }
    }
}
