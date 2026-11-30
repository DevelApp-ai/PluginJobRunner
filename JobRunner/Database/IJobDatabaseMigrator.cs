using System.Threading;
using System.Threading.Tasks;

namespace JobRunner.Database
{
    /// <summary>
    /// Applies pending EF Core migrations to the PostgreSQL Jobs database
    /// (PJR #31).
    /// </summary>
    public interface IJobDatabaseMigrator
    {
        /// <summary>
        /// Creates the database when it does not exist yet (provider admin
        /// connection) and applies all pending migrations. Safe to call on
        /// every startup: with no pending migrations it is a no-op.
        /// </summary>
        Task MigrateAsync(CancellationToken cancellationToken = default);
    }
}
