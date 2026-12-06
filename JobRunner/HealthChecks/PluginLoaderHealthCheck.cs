using DevelApp.RuntimePluggableClassFactory;
using DevelApp.RuntimePluggableClassFactory.FilePlugin;
using JobRunner.JobExecutionFactory;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using PluginInterface;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace JobRunner.HealthChecks
{
    /// <summary>
    /// Health check for plugin loader
    /// Verifies that plugins can be loaded successfully
    /// </summary>
    public class PluginLoaderHealthCheck : IHealthCheck
    {
        private readonly IPluginLoader<IJobExecutor>? _pluginLoader;
        private readonly PluginClassFactory<IJobExecutor>? _pluginFactory;
        private readonly PluginValidationFailureState? _validationFailureState;

        /// <summary>
        /// Creates a new plugin loader health check
        /// </summary>
        /// <param name="pluginLoader">Plugin loader to check</param>
        /// <param name="pluginFactory">Plugin factory to check</param>
        /// <param name="validationFailureState">Tracks staged plugins rejected by security validation (PJR #40); optional for backward compatibility</param>
        public PluginLoaderHealthCheck(
            IPluginLoader<IJobExecutor>? pluginLoader = null,
            PluginClassFactory<IJobExecutor>? pluginFactory = null,
            PluginValidationFailureState? validationFailureState = null)
        {
            _pluginLoader = pluginLoader;
            _pluginFactory = pluginFactory;
            _validationFailureState = validationFailureState;
        }

        /// <summary>
        /// Name of the health check
        /// </summary>
        public string Name => "Plugin Loader";

        /// <summary>
        /// Checks the health of the plugin loader
        /// </summary>
        /// <param name="context">Health check context</param>
        /// <param name="cancellationToken">Cancellation token</param>
        /// <returns>Health check result</returns>
        public async Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context,
            CancellationToken cancellationToken = default)
        {
            try
            {
                // Check if plugin loader is available
                if (_pluginLoader == null)
                {
                    return HealthCheckResult.Degraded("Plugin loader not configured");
                }

                // Try to list all possible plugins
                var plugins = await _pluginLoader.ListAllPossiblePluginsAsync();

                // Check if we have any plugins loaded
                var pluginCount = 0;
                foreach (var plugin in plugins)
                {
                    pluginCount++;
                }

                // If we have a factory, report its view too. An empty plugin
                // directory or an empty factory is a VALID deployment state
                // (issue #27: a DB-less liveness probe must not report
                // Degraded while the scheduler runs fine) — the counts stay
                // visible in the message for monitoring.
                var factoryCount = 0;
                if (_pluginFactory != null)
                {
                    var allInstances = _pluginFactory.GetAllInstanceNamesDescriptionsAndVersions();
                    foreach (var instance in allInstances)
                    {
                        factoryCount++;
                    }
                }

                // Staged-but-REJECTED plugins are NOT a valid state (PJR #40):
                // every dispatch of their executors answers 400 PluginNotFound
                // while the pod looks perfectly healthy. Surface them here as
                // Degraded — /health/live stays HTTP 200 (liveness must stay
                // green per #18/#27), but the body names the rejected files.
                // Load failures (the catch below) remain Unhealthy, and a
                // missing loader remains Degraded.
                if (_validationFailureState != null)
                {
                    // A reload just enumerated the CURRENT plugin folder, so
                    // rejections whose files are gone (deployment fixed) can
                    // be dropped without a restart.
                    _validationFailureState.PruneMissingFiles();

                    if (_validationFailureState.HasFailures)
                    {
                        var rejected = _validationFailureState.Failures;
                        var details = string.Join(
                            "; ",
                            rejected.Take(10).Select(f => $"{Path.GetFileName(f.PluginFile)}: {f.Issues}"));

                        return HealthCheckResult.Degraded(
                            $"Plugin loader: {pluginCount} plugin(s) available, {factoryCount} loaded in factory, " +
                            $"but {rejected.Count} staged plugin file(s) REJECTED by security validation and NOT registered: {details}");
                    }
                }

                if (_pluginFactory != null)
                {
                    return HealthCheckResult.Healthy(
                        $"Plugin loader is healthy with {pluginCount} plugins available, {factoryCount} loaded in factory");
                }

                return HealthCheckResult.Healthy(
                    $"Plugin loader is healthy with {pluginCount} plugins available");
            }
            catch (Exception ex)
            {
                return HealthCheckResult.Unhealthy(
                    "Plugin loader health check failed",
                    ex);
            }
        }
    }
}
