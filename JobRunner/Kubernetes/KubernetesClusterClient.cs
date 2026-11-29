using k8s;
using k8s.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace JobRunner.Kubernetes
{
    /// <summary>
    /// Thin seam over the Kubernetes client so the dispatcher logic is unit
    /// testable (the generated k8s client's operations are static extension
    /// methods over IKubernetes, which mocks cannot intercept).
    /// </summary>
    public interface IKubernetesCluster
    {
        Task<V1Job> CreateJobAsync(V1Job job, string ns);
        Task<V1Job?> ReadJobAsync(string name, string ns);
        Task<V1PodList> ListPodsAsync(string ns, string labelSelector);
    }

    /// <summary>
    /// IKubernetes-backed implementation. The client itself is constructed in
    /// Startup per the workload-scoped options: in-cluster service account by
    /// default, or an explicit kubeconfig path/context for cross-cluster moves.
    /// </summary>
    public class KubernetesClusterClient : IKubernetesCluster
    {
        private readonly IKubernetes _client;
        private readonly int _timeoutSeconds;

        public KubernetesClusterClient(IKubernetes client, int timeoutSeconds = 30)
        {
            _client = client ?? throw new ArgumentNullException(nameof(client));
            _timeoutSeconds = timeoutSeconds;
        }

        public Task<V1Job> CreateJobAsync(V1Job job, string ns)
        {
            return _client.BatchV1.CreateNamespacedJobAsync(job, ns);
        }

        public Task<V1Job?> ReadJobAsync(string name, string ns)
        {
            return _client.BatchV1.ReadNamespacedJobAsync(name, ns);
        }

        public Task<V1PodList> ListPodsAsync(string ns, string labelSelector)
        {
            return _client.CoreV1.ListNamespacedPodAsync(ns, labelSelector: labelSelector, timeoutSeconds: _timeoutSeconds);
        }
    }
}
