using DevelApp.RuntimePluggableClassFactory;
using DevelApp.RuntimePluggableClassFactory.Async;
using DevelApp.RuntimePluggableClassFactory.Caching;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PluginInterface;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace JobRunner.JobExecutionFactory
{
    /// <summary>
    /// Seeds the plugin factories at host startup (PJR #35; Lars's decision
    /// 2026-11-29: seed-all-at-startup). PluginClassFactory only serves
    /// plugins that were explicitly allowed via AllowPlugin AND loaded into
    /// its store via RefreshPluginsAsync; without seeding the store starts
    /// empty and every api/Jobs/execute dispatch answers 400 PluginNotFound,
    /// including executors that are staged correctly in the plugin directory.
    /// The refresh-plugins endpoint cannot fill this gap either: it refreshes
    /// with the factory's (still empty) allow-list, which loads nothing.
    ///
    /// Seeding enumerates the loader's unfiltered discovery
    /// (ListAllPossiblePluginsAsync) once, allows every discovered plugin into
    /// each IJobExecutor factory (basic/resilient, async, cached), and
    /// refreshes their stores, so api/Jobs/execute and the capability demo
    /// endpoints work on unmodified deployments.
    /// </summary>
    public class PluginFactorySeedingService : IHostedService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<PluginFactorySeedingService> _logger;
        private readonly PluginValidationFailureState _validationFailureState;

        public PluginFactorySeedingService(
            IServiceProvider serviceProvider,
            ILogger<PluginFactorySeedingService> logger,
            PluginValidationFailureState validationFailureState)
        {
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _validationFailureState = validationFailureState ?? throw new ArgumentNullException(nameof(validationFailureState));
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            var loader = _serviceProvider.GetRequiredService<IPluginLoader<IJobExecutor>>();

            // Make plugin loading failures visible in the host log (stdout via
            // the console sink): without a subscriber the loader's
            // PluginLoadingFailed/SecurityValidationFailed events are silently
            // dropped, and a staged-but-unloadable plugin looks exactly like an
            // empty plugin directory (every dispatch answers 400 PluginNotFound).
            loader.PluginLoadingFailed += OnPluginLoadingFailed;
            loader.SecurityValidationFailed += OnSecurityValidationFailed;

            var discovered = await loader.ListAllPossiblePluginsAsync();

            var basicFactory = _serviceProvider.GetService<PluginClassFactory<IJobExecutor>>();
            var asyncFactory = _serviceProvider.GetService<AsyncPluginClassFactory<IJobExecutor>>();
            var cachedFactory = _serviceProvider.GetService<CachedPluginClassFactory<IJobExecutor>>();

            var factories = new PluginClassFactory<IJobExecutor>?[]
            {
                basicFactory,
                asyncFactory,
                cachedFactory
            };

            int seededFactories = 0;
            foreach (var factory in factories.Where(f => f != null))
            {
                foreach (var plugin in discovered)
                {
                    factory.AllowPlugin(plugin.ModuleName, plugin.PluginName, plugin.Version);
                }

                var refresh = await factory.RefreshPluginsAsync();
                if (refresh.Success)
                {
                    seededFactories++;
                }
                else
                {
                    _logger.LogWarning(
                        "Plugin factory seeding: refresh failed for {FactoryType} ({Count} plugin(s) discovered).",
                        factory.GetType().Name, discovered.Count());
                }
            }

            _logger.LogInformation(
                "Plugin factory seeding: {PluginCount} plugin(s) discovered, {FactoryCount} factory/factories seeded.",
                discovered.Count(), seededFactories);

            // PJR #40: a staged plugin that failed security validation looks
            // exactly like an empty plugin directory at the dispatch surface
            // (every dispatch answers 400 PluginNotFound) while the pod stays
            // Running and /health/live returns 200. Surface the rejections
            // loudly at startup so the operator (and the k8s test kit) gets
            // a pointer instead of eight downstream 400 legs.
            if (_validationFailureState.HasFailures)
            {
                foreach (var failure in _validationFailureState.Failures)
                {
                    _logger.LogError(
                        "Plugin REJECTED by security validation and NOT available for dispatch: {PluginFile} (folder {PluginFolder}, risk {RiskLevel}): {Issues}",
                        failure.PluginFile,
                        failure.PluginFolder,
                        failure.RiskLevel,
                        failure.Issues);
                }

                _logger.LogError(
                    "Plugin factory seeding completed with {Count} REJECTED plugin file(s); their executors answer 400 PluginNotFound until the deployment is fixed. See the Plugin Loader health check (/health/live) for the current rejection list.",
                    _validationFailureState.Failures.Count);
            }
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        private void OnPluginLoadingFailed(object? sender, PluginLoadingErrorEventArgs e)
        {
            _logger.LogWarning(
                e.Exception,
                "Plugin loading failed for module {Module} plugin {Name}: {Message}",
                e.ModuleName?.ToString(), e.PluginName?.ToString(), e.Message);
        }

        private void OnSecurityValidationFailed(object? sender, PluginSecurityValidationFailedEventArgs e)
        {
            var issues = e.ValidationResult?.Issues ?? new List<DevelApp.RuntimePluggableClassFactory.Security.SecurityIssue>();
            _logger.LogWarning(
                "Plugin security validation failed for {PluginFolder}: valid={IsValid} risk={RiskLevel} issues={Issues}",
                e.PluginFolder,
                e.ValidationResult?.IsValid,
                e.ValidationResult?.RiskLevel,
                string.Join("; ", issues.Select(i => $"{i.Code}: {i.Description}")));
        }
    }
}
