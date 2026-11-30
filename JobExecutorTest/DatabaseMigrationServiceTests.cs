using FluentAssertions;
using JobRunner.Database;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace JobExecutorTest
{
    /// <summary>
    /// Contract tests for the automatic startup migration (PJR #31):
    /// on by default, retries while the database is unreachable, and
    /// fails fast (throws) once Database:MigrateTimeoutSeconds is spent.
    /// </summary>
    public class DatabaseMigrationServiceTests
    {
        private static DatabaseMigrationService Service(
            Mock<IJobDatabaseMigrator> migrator,
            DatabaseOptions options)
        {
            var services = new ServiceCollection();
            services.AddSingleton(migrator.Object);
            var provider = services.BuildServiceProvider();
            return new DatabaseMigrationService(
                provider,
                NullLogger<DatabaseMigrationService>.Instance,
                options);
        }

        private static Mock<IJobDatabaseMigrator> Migrator()
        {
            var migrator = new Mock<IJobDatabaseMigrator>();
            migrator.Setup(m => m.MigrateAsync(It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);
            return migrator;
        }

        [Fact]
        public async Task SuccessOnFirstAttempt_CallsMigrateOnce()
        {
            var migrator = Migrator();
            var service = Service(migrator, new DatabaseOptions());

            await service.StartAsync(CancellationToken.None);

            migrator.Verify(m => m.MigrateAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task AutoMigrateDisabled_NeverCallsMigrate()
        {
            var migrator = Migrator();
            var options = new DatabaseOptions { AutoMigrate = false };
            var service = Service(migrator, options);

            await service.StartAsync(CancellationToken.None);

            migrator.Verify(m => m.MigrateAsync(It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task UnreachableDatabase_RetriesUntilSuccess()
        {
            var migrator = Migrator();
            migrator.SetupSequence(m => m.MigrateAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("pg starting"))
                .ThrowsAsync(new InvalidOperationException("pg starting"))
                .Returns(Task.CompletedTask);
            var options = new DatabaseOptions { MigrateTimeoutSeconds = 60, MigrateRetryDelaySeconds = 0 };
            var service = Service(migrator, options);

            await service.StartAsync(CancellationToken.None);

            migrator.Verify(m => m.MigrateAsync(It.IsAny<CancellationToken>()), Times.Exactly(3));
        }

        [Fact]
        public async Task DeadlineExceeded_FailsStartupWithFailFastException()
        {
            var migrator = Migrator();
            migrator.Setup(m => m.MigrateAsync(It.IsAny<CancellationToken>()))
                .ThrowsAsync(new InvalidOperationException("pg unreachable"));
            var options = new DatabaseOptions { MigrateTimeoutSeconds = 0, MigrateRetryDelaySeconds = 0 };
            var service = Service(migrator, options);

            var failure = await Assert.ThrowsAnyAsync<InvalidOperationException>(
                () => service.StartAsync(CancellationToken.None));

            failure.Message.Should().Contain("fail-fast");
            failure.Message.Should().Contain("Database:AutoMigrate=false");
            failure.InnerException.Should().NotBeNull();
        }

        [Fact]
        public async Task HostCancellation_PropagatesInsteadOfRetrying()
        {
            var migrator = Migrator();
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();
            migrator.Setup(m => m.MigrateAsync(It.IsAny<CancellationToken>()))
                .Returns(Task.FromCanceled(cancelled.Token));
            var options = new DatabaseOptions { MigrateTimeoutSeconds = 60, MigrateRetryDelaySeconds = 0 };
            var service = Service(migrator, options);

            // Cancellation must surface as OperationCanceledException, never be
            // swallowed into the retry loop or wrapped as a migration failure.
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => service.StartAsync(cancelled.Token));

            migrator.Verify(m => m.MigrateAsync(It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public void Defaults_AreOnByDefaultWith60sBudgetAnd5sRetryDelay()
        {
            var options = new DatabaseOptions();

            options.AutoMigrate.Should().BeTrue();
            options.MigrateTimeoutSeconds.Should().Be(60);
            options.MigrateRetryDelaySeconds.Should().Be(5);
        }
    }
}
