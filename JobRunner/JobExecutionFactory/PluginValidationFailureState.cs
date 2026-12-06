using DevelApp.RuntimePluggableClassFactory;
using PluginInterface;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace JobRunner.JobExecutionFactory
{
    /// <summary>
    /// Tracks plugin files that were REJECTED by security validation (PJR #40).
    /// A staged plugin whose assembly fails validation (e.g. SEC998 because its
    /// dependency DLLs cannot be resolved) never registers its executors, so
    /// every dispatch of them answers 400 PluginNotFound while the pod itself
    /// looks perfectly healthy at the surface (Running, /health/live 200,
    /// migration and seeding "survive"). This state makes the rejection visible
    /// beyond a single WRN log line:
    /// - the seeding service logs an ERROR summary at startup,
    /// - the plugin-loader health check reports Degraded with the rejection list,
    /// so operators (and the k8s test kit) see that staged executors are NOT
    /// available, instead of debugging 400s with no pointer.
    ///
    /// The state subscribes itself to the plugin loaders' SecurityValidationFailed
    /// events, so every load pass (startup seeding AND health-check reloads)
    /// records current rejections. Entries for files that no longer exist on
    /// disk are pruned by the health check after its reload, so fixing the
    /// deployment clears the Degraded state without a restart.
    /// </summary>
    public class PluginValidationFailureState
    {
        /// <summary>
        /// A staged plugin file that failed security validation.
        /// </summary>
        public sealed record ValidationFailure(
            string PluginFile,
            string PluginFolder,
            string Issues,
            string RiskLevel);

        private readonly ConcurrentDictionary<string, ValidationFailure> _failures =
            new ConcurrentDictionary<string, ValidationFailure>(StringComparer.OrdinalIgnoreCase);

        public PluginValidationFailureState(
            IPluginLoader<IJobExecutor>? basicLoader = null,
            IPluginLoader<IJobExecutor<MergeSortInput, MergeSortOutput>>? typedLoader = null)
        {
            if (basicLoader != null)
            {
                basicLoader.SecurityValidationFailed += OnSecurityValidationFailed;
            }

            if (typedLoader != null)
            {
                typedLoader.SecurityValidationFailed += OnSecurityValidationFailed;
            }
        }

        /// <summary>
        /// Currently remembered rejections, keyed by plugin file path.
        /// </summary>
        public IReadOnlyCollection<ValidationFailure> Failures => _failures.Values.ToArray();

        /// <summary>
        /// True when at least one staged plugin file is currently rejected.
        /// </summary>
        public bool HasFailures => !_failures.IsEmpty;

        private void OnSecurityValidationFailed(object? sender, PluginSecurityValidationFailedEventArgs args)
        {
            // Only actual REJECTIONS (IsValid=false) are tracked; warnings for
            // assemblies that still load (SEC501 Medium etc.) stay in the log.
            if (args.ValidationResult == null || args.ValidationResult.IsValid)
            {
                return;
            }

            var issues = string.Join("; ", args.ValidationResult.Issues.Select(i => $"{i.Code}: {i.Description}"));
            var failure = new ValidationFailure(
                args.PluginFolder ?? "unknown",
                args.PluginPath ?? "unknown",
                issues,
                args.ValidationResult.RiskLevel.ToString());
            _failures[failure.PluginFile] = failure;
        }

        /// <summary>
        /// Drops remembered rejections whose plugin files no longer exist on
        /// disk, so a fixed deployment clears the Degraded health state.
        /// </summary>
        /// <returns>Number of pruned entries.</returns>
        public int PruneMissingFiles()
        {
            var stale = _failures.Where(kvp => !File.Exists(kvp.Key)).Select(kvp => kvp.Key).ToList();
            foreach (var key in stale)
            {
                _failures.TryRemove(key, out _);
            }

            return stale.Count;
        }
    }
}
