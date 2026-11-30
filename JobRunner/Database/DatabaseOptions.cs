namespace JobRunner.Database
{
    /// <summary>
    /// Automatic database migration options (PJR #31; Lars's decisions
    /// 2026-11-30: on by default, fail-fast). Migrations run once at host
    /// startup, before Kestrel starts accepting requests. If the database
    /// does not become reachable and fully migrated within the timeout,
    /// host startup fails so an unreachable PostgreSQL stays visible.
    /// </summary>
    public class DatabaseOptions
    {
        public const string ConfigSection = "Database";

        /// <summary>
        /// Apply pending migrations automatically at startup (default true).
        /// Opt out with Database:AutoMigrate=false (env
        /// Database__AutoMigrate=false) when an external step owns migrations.
        /// </summary>
        public bool AutoMigrate { get; set; } = true;

        /// <summary>
        /// Total startup budget for the migration including retries, in
        /// seconds (default 60). Exceeding it fails host startup (fail-fast).
        /// </summary>
        public int MigrateTimeoutSeconds { get; set; } = 60;

        /// <summary>
        /// Wait between migration attempts while the database is unreachable,
        /// in seconds (default 5).
        /// </summary>
        public int MigrateRetryDelaySeconds { get; set; } = 5;
    }
}
