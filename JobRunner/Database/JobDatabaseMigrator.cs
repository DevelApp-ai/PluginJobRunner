using System;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using JobExecutorModel;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace JobRunner.Database
{
    /// <summary>
    /// Applies pending EF Core migrations to the PostgreSQL Jobs database
    /// (PJR #31). MigrateAsync creates the database when it does not exist
    /// yet (the provider creates it over an admin connection), so a fresh
    /// PostgreSQL deployment needs no external schema step.
    ///
    /// A session-level advisory lock serializes concurrent migrators (for
    /// example the overlap of two replicas during a rolling update): the
    /// second pod waits on the lock instead of racing the first pod's
    /// migration transaction. The lock lives on the context's own
    /// connection and is released explicitly afterwards.
    /// </summary>
    public class JobDatabaseMigrator : IJobDatabaseMigrator
    {
        private const string LockKey = "PluginJobRunner:JobDatabase:migrate";

        private readonly JobDbContext _dbContext;

        public JobDatabaseMigrator(JobDbContext dbContext)
        {
            _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        }

        public async Task MigrateAsync(CancellationToken cancellationToken = default)
        {
            var connection = (NpgsqlConnection)_dbContext.Database.GetDbConnection();
            var wasOpen = connection.State == ConnectionState.Open;
            if (!wasOpen)
            {
                await connection.OpenAsync(cancellationToken);
            }

            try
            {
                await ExecuteAsync(connection,
                    "SELECT pg_advisory_lock(hashtext('" + LockKey + "'))",
                    cancellationToken);
                try
                {
                    await _dbContext.Database.MigrateAsync(cancellationToken);
                }
                finally
                {
                    await ExecuteAsync(connection,
                        "SELECT pg_advisory_unlock(hashtext('" + LockKey + "'))",
                        cancellationToken);
                }
            }
            finally
            {
                if (!wasOpen)
                {
                    await connection.CloseAsync();
                }
            }
        }

        private static async Task ExecuteAsync(
            NpgsqlConnection connection,
            string commandText,
            CancellationToken cancellationToken)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = commandText;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }
}
