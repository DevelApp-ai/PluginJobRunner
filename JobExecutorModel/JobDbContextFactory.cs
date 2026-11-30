using System;
using JobExecutorModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace JobExecutorModel
{
    /// <summary>
    /// Design-time factory for EF Core tooling (dotnet ef) targeting the
    /// PostgreSQL (Npgsql) provider (PJR #29). The connection string here is
    /// never used to connect: design-time operations such as
    /// `dotnet ef migrations add` only build the model.
    /// </summary>
    public class JobDbContextFactory : IDesignTimeDbContextFactory<JobDbContext>
    {
        public JobDbContext CreateDbContext(string[] args)
        {
            var optionsBuilder = new DbContextOptionsBuilder<JobDbContext>();
            var connectionString =
                "Host=localhost;Port=5432;Database=JobDatabase;Username=postgres;Password=postgres";
            optionsBuilder.UseNpgsql(connectionString);

            return new JobDbContext(optionsBuilder.Options);
        }
    }
}
