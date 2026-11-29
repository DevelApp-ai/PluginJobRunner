using System;

namespace JobRunner.Kubernetes
{
    /// <summary>
    /// The submission the emit source derives from a Quartz fire, mapped through
    /// the blessed shared contract (decision #89, PJR-1/PJR-2 metadata): a
    /// portable job record is one Job row, and the same fields travel to the
    /// created batch/v1 Job as labels and environment variables.
    /// </summary>
    public class KubernetesJobSubmission
    {
        public string WorkloadId { get; set; } = "pjr";
        public string TriggerId { get; set; } = string.Empty;
        public string? TriggerExpression { get; set; }
        public string CorrelationId { get; set; } = string.Empty;
        public string? EmittedBy { get; set; }
        public string? JobExecutorName { get; set; }
        public string? JobData { get; set; }
        public DateTimeOffset ScheduledFireTimeUtc { get; set; }
        public DateTimeOffset? NextFireAtUtc { get; set; }
    }

    /// <summary>
    /// Result of an idempotent create: CreatedNew=false means a Job with the
    /// same deterministic name already existed (moved workload re-schedule or
    /// duplicate fire), which must NOT be treated as a new fire.
    /// </summary>
    public class KubernetesJobCreateResult
    {
        public string JobName { get; set; } = string.Empty;
        public bool CreatedNew { get; set; }
        public string? JobUid { get; set; }
    }
}
