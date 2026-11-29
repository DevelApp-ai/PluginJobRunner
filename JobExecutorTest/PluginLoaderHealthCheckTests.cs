using DevelApp.RuntimePluggableClassFactory;
using DevelApp.RuntimePluggableClassFactory.Interface;
using DevelApp.Utility.Model;
using JobRunner.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Moq;
using PluginInterface;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace JobExecutorTest
{
    /// <summary>
    /// Contract tests for the plugin loader health check (issue #27):
    /// an empty plugin directory or an empty factory is a VALID deployment
    /// state and must report Healthy on the liveness path, while load errors
    /// stay Unhealthy and a missing loader stays Degraded.
    /// </summary>
    public class PluginLoaderHealthCheckTests
    {
        private static Mock<IPluginLoader<IJobExecutor>> LoaderWith(int pluginCount)
        {
            var loader = new Mock<IPluginLoader<IJobExecutor>>();
            loader.Setup(l => l.ListAllPossiblePluginsAsync())
                .ReturnsAsync(Enumerable.Range(0, pluginCount).Select(_ =>
                    (default(NamespaceString), default(IdentifierString),
                     default(SemanticVersionNumber), default(string), default(Type))));
            return loader;
        }

        [Fact]
        public async Task EmptyPluginDirectory_ReportsHealthyNotDegraded()
        {
            var check = new PluginLoaderHealthCheck(
                pluginLoader: LoaderWith(0).Object,
                pluginFactory: null);

            var result = await check.CheckHealthAsync(new HealthCheckContext());

            Assert.Equal(HealthStatus.Healthy, result.Status);
            Assert.Contains("0 plugins available", result.Description);
        }

        [Fact]
        public async Task NullLoader_ReportsDegraded()
        {
            var check = new PluginLoaderHealthCheck(pluginLoader: null, pluginFactory: null);

            var result = await check.CheckHealthAsync(new HealthCheckContext());

            Assert.Equal(HealthStatus.Degraded, result.Status);
        }

        [Fact]
        public async Task LoaderThrowing_ReportsUnhealthy()
        {
            var loader = new Mock<IPluginLoader<IJobExecutor>>();
            loader.Setup(l => l.ListAllPossiblePluginsAsync())
                .ThrowsAsync(new InvalidOperationException("plugin dir unreadable"));

            var check = new PluginLoaderHealthCheck(pluginLoader: loader.Object, pluginFactory: null);

            var result = await check.CheckHealthAsync(new HealthCheckContext());

            Assert.Equal(HealthStatus.Unhealthy, result.Status);
        }

        [Fact]
        public async Task PluginsAvailable_ReportsHealthyWithCount()
        {
            var check = new PluginLoaderHealthCheck(
                pluginLoader: LoaderWith(2).Object,
                pluginFactory: null);

            var result = await check.CheckHealthAsync(new HealthCheckContext());

            Assert.Equal(HealthStatus.Healthy, result.Status);
            Assert.Contains("2 plugins available", result.Description);
        }
    }
}
