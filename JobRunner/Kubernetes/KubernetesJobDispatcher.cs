using k8s.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace JobRunner.Kubernetes
{
    /// <summary>
    /// Creates and observes batch/v1 Jobs for the Kubernetes job executor
    /// (PJR #19). Creates are idempotent by deterministic name; observations
    /// preserve terminal reasons and restart counts for the job record.
    /// </summary>
    public interface IKubernetesJobDispatcher
    {
        /// <summary>
        /// Create the batch/v1 Job for the fire, or return CreatedNew=false when
        /// a Job with the same deterministic name already exists (moved workload
        /// re-schedule / duplicate fire). Never double-fires.
        /// </summary>
        Task<KubernetesJobCreateResult> EnsureCreatedAsync(KubernetesJobSubmission submission, string ns);

        /// <summary>
        /// Observe the current status of a created Job (status conditions,
        /// success/failure counts, container restarts over its pods).
        /// </summary>
        Task<KubernetesJobObservation> ObserveAsync(string jobName, string ns);
    }

    public class KubernetesJobDispatcher : IKubernetesJobDispatcher
    {
        public const string ManagedByLabel = "app.kubernetes.io/managed-by";
        public const string ManagedByValue = "pluginjobrunner";
        public const string WorkloadLabelPrefix = "pjr.develapp.ai/workload";
        public const string CorrelationLabelPrefix = "pjr.develapp.ai/correlation-id";
        public const string TriggerLabelPrefix = "pjr.develapp.ai/trigger-id";

        private readonly IKubernetesCluster _cluster;
        private readonly KubernetesJobExecutorOptions _options;

        public KubernetesJobDispatcher(IKubernetesCluster cluster, KubernetesJobExecutorOptions options)
        {
            _cluster = cluster ?? throw new ArgumentNullException(nameof(cluster));
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        public async Task<KubernetesJobCreateResult> EnsureCreatedAsync(KubernetesJobSubmission submission, string ns)
        {
            if (submission is null) throw new ArgumentNullException(nameof(submission));

            var name = KubernetesJobNameFactory.Create(submission.WorkloadId, submission.TriggerId, submission.ScheduledFireTimeUtc);
            var job = BuildJob(name, submission);

            try
            {
                var created = await _cluster.CreateJobAsync(job, ns);
                return new KubernetesJobCreateResult
                {
                    JobName = name,
                    CreatedNew = true,
                    JobUid = created?.Metadata?.Uid
                };
            }
            catch (Exception)
            {
                // Idempotency: the deterministic name already exists on this
                // cluster (re-schedule after a move, or a duplicate fire). Treat
                // an existing Job as already-fired instead of double-firing; any
                // other error propagates.
                var existing = await _cluster.ReadJobAsync(name, ns);
                if (existing != null)
                {
                    return new KubernetesJobCreateResult
                    {
                        JobName = name,
                        CreatedNew = false,
                        JobUid = existing?.Metadata?.Uid
                    };
                }

                throw;
            }
        }

        public async Task<KubernetesJobObservation> ObserveAsync(string jobName, string ns)
        {
            if (string.IsNullOrWhiteSpace(jobName)) throw new ArgumentException("Job name is required.", nameof(jobName));

            var job = await _cluster.ReadJobAsync(jobName, ns)
                ?? throw new InvalidOperationException($"Kubernetes Job '{jobName}' not found in namespace '{ns}'.");

            var status = job.Status ?? new V1JobStatus();
            var observation = new KubernetesJobObservation
            {
                JobName = jobName,
                Active = (status.Active ?? 0) > 0,
                Succeeded = status.Succeeded ?? 0,
                Failed = status.Failed ?? 0,
                CompletionTimeUtc = status.CompletionTime
            };

            if (status.Conditions != null)
            {
                foreach (var condition in status.Conditions)
                {
                    if (!string.Equals(condition.Status, "True", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (string.Equals(condition.Type, "Complete", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(condition.Type, "Succeeded", StringComparison.OrdinalIgnoreCase))
                    {
                        observation.Terminal = true;
                        observation.SucceededTerminal = true;
                        observation.TerminalReason = condition.Reason;
                        observation.TerminalMessage = condition.Message;
                        break;
                    }

                    if (string.Equals(condition.Type, "Failed", StringComparison.OrdinalIgnoreCase))
                    {
                        observation.Terminal = true;
                        observation.SucceededTerminal = false;
                        observation.TerminalReason = condition.Reason;
                        observation.TerminalMessage = condition.Message;
                        break;
                    }
                }
            }

            // Container restarts over the Job's pods (job-name label is set by
            // the batch/v1 Job controller on its pods). pods:read only.
            var pods = await _cluster.ListPodsAsync(ns, $"job-name={jobName}");
            if (pods?.Items != null)
            {
                foreach (var pod in pods.Items)
                {
                    if (pod.Status?.ContainerStatuses == null)
                    {
                        continue;
                    }
                    foreach (var container in pod.Status.ContainerStatuses)
                    {
                        observation.TotalContainerRestarts += container.RestartCount;
                    }
                }
            }

            return observation;
        }

        private V1Job BuildJob(string name, KubernetesJobSubmission submission)
        {
            var labels = new Dictionary<string, string>
            {
                [ManagedByLabel] = ManagedByValue,
                [WorkloadLabelPrefix] = submission.WorkloadId,
                [CorrelationLabelPrefix] = submission.CorrelationId,
                [TriggerLabelPrefix] = submission.TriggerId
            };
            if (_options.Labels != null)
            {
                foreach (var label in _options.Labels)
                {
                    labels[label.Key] = label.Value;
                }
            }

            var env = new List<V1EnvVar>
            {
                new V1EnvVar("PJR_WORKLOAD_ID", submission.WorkloadId),
                new V1EnvVar("PJR_TRIGGER_ID", submission.TriggerId),
                new V1EnvVar("PJR_CORRELATION_ID", submission.CorrelationId)
            };
            if (submission.TriggerExpression != null) env.Add(new V1EnvVar("PJR_TRIGGER_EXPRESSION", submission.TriggerExpression));
            if (submission.EmittedBy != null) env.Add(new V1EnvVar("PJR_EMITTED_BY", submission.EmittedBy));
            if (submission.JobExecutorName != null) env.Add(new V1EnvVar("PJR_JOB_EXECUTOR", submission.JobExecutorName));
            if (submission.JobData != null) env.Add(new V1EnvVar("PJR_JOB_DATA", submission.JobData));
            env.Add(new V1EnvVar("PJR_SCHEDULED_FIRE_UTC", submission.ScheduledFireTimeUtc.UtcDateTime.ToString("O")));

            var container = new V1Container(
                name: "job",
                image: _options.Image,
                env: env,
                imagePullPolicy: _options.ImagePullPolicy)
            {
                Command = _options.ContainerCommand,
                Args = _options.ContainerArgs
            };

            var jobSpec = new V1JobSpec(
                template: new V1PodTemplateSpec(
                    metadata: new V1ObjectMeta(labels: labels),
                    spec: new V1PodSpec(restartPolicy: "Never", containers: new List<V1Container> { container })),
                backoffLimit: _options.JobBackoffLimit)
            {
                TtlSecondsAfterFinished = _options.JobTtlSecondsAfterFinished > 0
                    ? _options.JobTtlSecondsAfterFinished
                    : null,
                ActiveDeadlineSeconds = _options.JobActiveDeadlineSeconds > 0
                    ? _options.JobActiveDeadlineSeconds
                    : null
            };

            return new V1Job(
                metadata: new V1ObjectMeta(name: name, labels: labels),
                spec: jobSpec);
        }
    }
}
