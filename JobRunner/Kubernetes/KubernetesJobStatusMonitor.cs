using JobExecutorModel;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace JobRunner.Kubernetes
{
    /// <summary>
    /// Polls the shared job records for in-flight batch/v1 Jobs and reports
    /// status, terminal reasons and container restarts back into the Job row
    /// (PJR #19). Only registered when the module is enabled (default-off, G4).
    ///
    /// After a workload move between clusters the rows carry the batch/v1 Job
    /// name, so the destination runner resumes observation from the record.
    /// </summary>
    public class KubernetesJobStatusMonitor : BackgroundService
    {
        private readonly IServiceProvider _provider;
        private readonly KubernetesJobExecutorOptions _options;
        private readonly ILogger<KubernetesJobStatusMonitor> _logger;

        public KubernetesJobStatusMonitor(
            IServiceProvider provider,
            KubernetesJobExecutorOptions options,
            ILogger<KubernetesJobStatusMonitor> logger)
        {
            _provider = provider ?? throw new ArgumentNullException(nameof(provider));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation(
                "Kubernetes job status monitor started (poll interval {PollSeconds}s).",
                _options.PollIntervalSeconds);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await PollOnceAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Kubernetes job status poll failed: {ErrorMessage}", ex.Message);
                }

                var delaySeconds = _options.PollIntervalSeconds <= 0 ? 15 : _options.PollIntervalSeconds;
                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);
            }
        }

        private async Task PollOnceAsync(CancellationToken stoppingToken)
        {
            using (var scope = _provider.CreateScope())
            {
                var store = scope.ServiceProvider.GetRequiredService<KubernetesJobRecordStore>();
                var dispatcher = scope.ServiceProvider.GetRequiredService<IKubernetesJobDispatcher>();
                var ns = _options.Namespace ?? KubernetesNamespaceResolver.Resolve() ?? "default";

                foreach (var job in await store.GetInFlightAsync())
                {
                    stoppingToken.ThrowIfCancellationRequested();

                    var jobName = KubernetesJobRecordStore.ExtractJobName(job);
                    if (string.IsNullOrEmpty(jobName))
                    {
                        continue;
                    }

                    try
                    {
                        var observation = await dispatcher.ObserveAsync(jobName!, ns);
                        await store.ApplyObservationAsync(job, observation);
                    }
                    catch (InvalidOperationException ex) when (ex.Message.Contains("not found"))
                    {
                        // Job TTL-GC'd or created on another cluster before
                        // terminal observation: keep the record moving.
                        await store.MarkMissingAsync(job);
                        _logger.LogWarning(
                            "Kubernetes Job {JobName} no longer observable in namespace {Namespace}; row marked missing.",
                            jobName, ns);
                    }
                }
            }
        }
    }
}
