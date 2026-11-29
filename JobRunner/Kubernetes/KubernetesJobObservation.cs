using System;

namespace JobRunner.Kubernetes
{
    /// <summary>
    /// Observation of a created batch/v1 Job, mapped to the shared job record
    /// so status, restarts and terminal reasons stay observable after a
    /// workload move between clusters (PJR #19).
    /// </summary>
    public class KubernetesJobObservation
    {
        public string JobName { get; set; } = string.Empty;

        /// <summary>
        /// Active pod count > 0 while the Job is running.
        /// </summary>
        public bool Active { get; set; }

        public int Succeeded { get; set; }
        public int Failed { get; set; }

        /// <summary>
        /// Terminal state reached and which one (Succeeded/Failed); the reason
        /// and message from the batch/v1 Job status conditions are preserved.
        /// </summary>
        public bool Terminal { get; set; }
        public bool SucceededTerminal { get; set; }
        public string? TerminalReason { get; set; }
        public string? TerminalMessage { get; set; }

        /// <summary>
        /// Sum of container restart counts over the Job's pods (pods:read only,
        /// per the rig's job-runner RBAC).
        /// </summary>
        public int TotalContainerRestarts { get; set; }

        public DateTimeOffset? CompletionTimeUtc { get; set; }
    }
}
