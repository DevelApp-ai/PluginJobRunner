using System.Collections.Generic;

namespace JobRunner.Kubernetes
{
    /// <summary>
    /// Configuration for the Kubernetes job executor (decision DevelApp-Repo-Global
    /// #89 / PJR #19): Quartz schedules materialize as batch/v1 Jobs on the target
    /// cluster, status is reported back into the Job record.
    ///
    /// The whole module is opt-in and DEFAULT-OFF (org G4): with Enabled=false no
    /// Kubernetes client, no Quartz job and no monitor is registered.
    ///
    /// Workload portability across clusters: the executor identity is
    /// workload-scoped (WorkloadId) and the target cluster is carried with the
    /// workload definition (KubeConfigPath/KubeContext override the in-cluster
    /// defaults), so a workload moved between clusters takes its runner with it.
    /// </summary>
    public class KubernetesJobExecutorOptions
    {
        public const string ConfigSection = "KubernetesJobExecutor";

        /// <summary>
        /// Master switch, default-off per org G4. When false the module is inert.
        /// Env switch: KubernetesJobExecutor__Enabled=true.
        /// </summary>
        public bool Enabled { get; set; }

        /// <summary>
        /// Workload-scoped executor identity. Travels with the workload definition
        /// so the same workload moved between clusters keeps its runner identity
        /// (labels, job name prefix). Defaults to "pjr".
        /// </summary>
        public string WorkloadId { get; set; } = "pjr";

        /// <summary>
        /// Target namespace for created batch/v1 Jobs. Null = the namespace of the
        /// in-cluster service account (or "default" outside a cluster).
        /// </summary>
        public string? Namespace { get; set; }

        /// <summary>
        /// Target cluster override for cross-cluster moves: path to a kubeconfig
        /// describing the target cluster. Null = in-cluster configuration (or the
        /// ambient kubeconfig in local development).
        /// </summary>
        public string? KubeConfigPath { get; set; }

        /// <summary>
        /// kubeconfig context to use when KubeConfigPath is set (the workload
        /// definition carries the cluster context, not a cluster-local singleton).
        /// </summary>
        public string? KubeContext { get; set; }

        /// <summary>
        /// Container image the created batch/v1 Job runs. Required when Enabled.
        /// </summary>
        public string? Image { get; set; }

        /// <summary>
        /// Image pull policy for the created Job's container (default IfNotPresent).
        /// </summary>
        public string ImagePullPolicy { get; set; } = "IfNotPresent";

        /// <summary>
        /// Optional fixed container command for the created Job (argv style).
        /// Null = the image entrypoint.
        /// </summary>
        public List<string>? ContainerCommand { get; set; }

        /// <summary>
        /// Optional fixed container args for the created Job.
        /// </summary>
        public List<string>? ContainerArgs { get; set; }

        /// <summary>
        /// Trigger identity of the scheduled emit source (Quartz trigger identity,
        /// persisted to Job.TriggerId). Defaults to "kubernetes-job-source".
        /// </summary>
        public string TriggerId { get; set; } = "kubernetes-job-source";

        /// <summary>
        /// Cron expression that drives the emit job (Quartz cron, default once a
        /// minute).
        /// </summary>
        public string EmitCronExpression { get; set; } = "0 * * * * ?";

        /// <summary>
        /// ttlSecondsAfterFinished on created Jobs so completed Jobs are garbage
        /// collected by the cluster (default 1 hour; 0 = keep forever).
        /// </summary>
        public int JobTtlSecondsAfterFinished { get; set; } = 3600;

        /// <summary>
        /// backoffLimit on created Jobs (max retries per fire; default 2).
        /// </summary>
        public int JobBackoffLimit { get; set; } = 2;

        /// <summary>
        /// activeDeadlineSeconds on created Jobs; 0 = no deadline.
        /// </summary>
        public int JobActiveDeadlineSeconds { get; set; }

        /// <summary>
        /// Interval for the status monitor polling in-flight Jobs (default 15s).
        /// </summary>
        public int PollIntervalSeconds { get; set; } = 15;

        /// <summary>
        /// Extra labels applied to created batch/v1 Jobs (in addition to the
        /// workload/correlation/trigger labels).
        /// </summary>
        public Dictionary<string, string>? Labels { get; set; }
    }
}
