using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace JobRunner.Database
{
    /// <summary>
    /// Runs automatic database migration once at host startup, before
    /// Kestrel starts accepting requests (PJR #31; fail-fast decision
    /// 2026-11-30). While the database is unreachable, attempts are
    /// retried inside Database:MigrateTimeoutSeconds; if migration has
    /// not succeeded by then, host startup fails and the pod restarts -
    /// an unreachable or unmigrated PostgreSQL stays visible instead of
    /// only degrading the readiness probe.
    /// </summary>
    public class DatabaseMigrationService : IHostedService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<DatabaseMigrationService> _logger;
        private readonly DatabaseOptions _options;

        public DatabaseMigrationService(
            IServiceProvider serviceProvider,
            ILogger<DatabaseMigrationService> logger,
            DatabaseOptions options)
        {
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        public async Task StartAsync(CancellationToken cancellationToken)
        {
            if (!_options.AutoMigrate)
            {
                _logger.LogInformation(
                    "Database auto-migration is disabled (Database:AutoMigrate=false); " +
                    "an external step must apply migrations before the Jobs API is used.");
                return;
            }

            var deadline = DateTime.UtcNow.AddSeconds(Math.Max(0, _options.MigrateTimeoutSeconds));
            var retryDelay = TimeSpan.FromSeconds(Math.Max(0, _options.MigrateRetryDelaySeconds));
            var attempt = 1;

            while (true)
            {
                try
                {
                    using (var scope = _serviceProvider.CreateScope())
                    {
                        var migrator = scope.ServiceProvider.GetRequiredService<IJobDatabaseMigrator>();
                        await migrator.MigrateAsync(cancellationToken);
                    }

                    _logger.LogInformation(
                        "Database migrations applied (attempt {Attempt}).", attempt);
                    return;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    if (DateTime.UtcNow >= deadline)
                    {
                        throw new InvalidOperationException(
                            $"Database migration did not succeed within {_options.MigrateTimeoutSeconds}s after " +
                            $"{attempt} attempt(s); failing startup (fail-fast). Check the " +
                            "ConnectionStrings:JobDatabase PostgreSQL connection, raise " +
                            "Database:MigrateTimeoutSeconds, or disable auto-migration with " +
                            "Database:AutoMigrate=false.",
                            ex);
                    }

                    _logger.LogWarning(ex,
                        "Database migration attempt {Attempt} failed; retrying.", attempt);
                    attempt++;
                    await Task.Delay(retryDelay, cancellationToken);
                }
            }
        }

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
