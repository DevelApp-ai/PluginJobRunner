using JobExecutorModel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Quartz;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace JobRunner.Kubernetes
{
    /// <summary>
    /// The Quartz job source of the Kubernetes executor (PJR #19, decision #89):
    /// on each scheduled fire it materializes the workload as a batch/v1 Job on
    /// the target cluster via the in-cluster service account (or the
    /// workload-carried kubeconfig context for cross-cluster moves).
    ///
    /// Idempotency after a workload move: the batch/v1 Job name is derived
    /// deterministically from (workload, trigger, fire time); a re-fire of the
    /// same schedule on the destination cluster hits the 409 path and records
    /// createdNew=false instead of double-firing. In-flight state is
    /// reconstructable from the Job row (k8s-job marker message).
    /// </summary>
    [DisallowConcurrentExecution]
    public class KubernetesEmitJob : IJob
    {
        private readonly IKubernetesJobDispatcher _dispatcher;
        private readonly KubernetesJobExecutorOptions _options;
        private readonly ILogger<KubernetesEmitJob> _logger;

        public KubernetesEmitJob(
            IKubernetesJobDispatcher dispatcher,
            KubernetesJobExecutorOptions options,
            ILogger<KubernetesEmitJob> logger)
        {
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        public async Task Execute(IJobExecutionContext context)
        {
            var fireTime = context.ScheduledFireTimeUtc ?? DateTimeOffset.UtcNow;
            var correlationId = fireTime.UtcDateTime.ToString("yyyyMMddHHmmss");
            var submission = new KubernetesJobSubmission
            {
                WorkloadId = _options.WorkloadId,
                TriggerId = _options.TriggerId,
                TriggerExpression = _options.EmitCronExpression,
                CorrelationId = $"pjr-{_options.WorkloadId}-{correlationId}",
                EmittedBy = "PluginJobRunner",
                ScheduledFireTimeUtc = fireTime,
                NextFireAtUtc = context.NextFireTimeUtc
            };

            var ns = ResolveNamespace();

            try
            {
                var result = await _dispatcher.EnsureCreatedAsync(submission, ns);

                // Persist the record (created or idempotent re-fire) so status
                // stays observable across clusters.
                using (var scope = context.Scheduler.Context.GetServiceScope())
                {
                    var store = scope.ServiceProvider.GetRequiredService<KubernetesJobRecordStore>();
                    await store.RecordEmitAsync(submission, result);
                }

                if (result.CreatedNew)
                {
                    _logger.LogInformation(
                        "Kubernetes workload {Workload} fired: batch/v1 Job {JobName} created in namespace {Namespace}.",
                        _options.WorkloadId, result.JobName, ns);
                }
                else
                {
                    _logger.LogInformation(
                        "Kubernetes workload {Workload} fire already materialized: batch/v1 Job {JobName} exists in namespace {Namespace} (idempotent re-schedule).",
                        _options.WorkloadId, result.JobName, ns);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "Kubernetes workload {Workload} fire failed: {ErrorMessage}. The fire will not be retried by the source; the next scheduled fire is unaffected.",
                    _options.WorkloadId, ex.Message);
                // Swallow: a failed fire must not kill the scheduler; the next
                // fire is unaffected and errors are observable in the log.
            }
        }

        private string ResolveNamespace()
        {
            if (!string.IsNullOrWhiteSpace(_options.Namespace))
            {
                return _options.Namespace;
            }

            // In-cluster service account namespace; sensible default outside.
            return KubernetesNamespaceResolver.Resolve() ?? "default";
        }
    }

    /// <summary>
    /// Resolve the in-cluster namespace from the service account token directory.
    /// Kept small and static for testability.
    /// </summary>
    public static class KubernetesNamespaceResolver
    {
        public const string ServiceAccountNamespacePath =
            "/var/run/secrets/kubernetes.io/serviceaccount/namespace";

        public static Func<string, string?>? FileReadOverride;

        public static string? Resolve()
        {
            var read = FileReadOverride ?? new Func<string, string?>(System.IO.File.ReadAllText);
            try
            {
                var ns = read(ServiceAccountNamespacePath);
                return string.IsNullOrWhiteSpace(ns) ? null : ns.Trim();
            }
            catch
            {
                return null;
            }
        }
    }

    internal static class SchedulerContextExtensions
    {
        /// <summary>
        /// The Quartz scheduler context carries the root service provider (set
        /// by the Quartz wiring in Startup), letting the job create a DI scope
        /// for scoped services (JobDbContext).
        /// </summary>
        public static IServiceScope GetServiceScope(this SchedulerContext schedulerContext)
        {
            if (schedulerContext.TryGetValue("ServiceProvider", out var value) && value is IServiceProvider provider)
            {
                var scopeFactory = provider.GetRequiredService<IServiceScopeFactory>();
                return scopeFactory.CreateScope();
            }

            throw new InvalidOperationException(
                "ServiceProvider is not registered in the Quartz scheduler context.");
        }
    }
}
