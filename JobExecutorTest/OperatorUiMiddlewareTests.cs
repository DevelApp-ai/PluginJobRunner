using JobRunner.ApiSecurity;
using JobRunner.Operator;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Xunit;

namespace JobExecutorTest
{
    // ApiKeyMiddleware reads a process-wide environment variable. Keep these
    // pipeline tests sequential with other collections so the value is stable.
    [CollectionDefinition("Operator API tests", DisableParallelization = true)]
    public sealed class OperatorApiTestCollection
    {
    }

    [Collection("Operator API tests")]
    public sealed class OperatorUiMiddlewareTests
    {
        [Theory]
        [InlineData("/api/operator")]
        [InlineData("/api/operator/overview")]
        [InlineData("/api/operator/jobs")]
        [InlineData("/api/operator/jobs/1")]
        [InlineData("/api/operator/jobs/1/anything")]
        [InlineData("/operator")]
        [InlineData("/operator/")]
        [InlineData("/operator/login")]
        [InlineData("/operator/logout")]
        [InlineData("/operator/assets/operator.js")]
        public async Task FlagOff_HidesEveryOperatorRouteBeforeAuthentication(string path)
        {
            var result = await RunPipeline(
                operatorEnabled: false,
                path: path,
                suppliedKey: null);

            Assert.Equal(StatusCodes.Status404NotFound, result.StatusCode);
            Assert.False(result.TerminalCalled);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("wrong")]
        public async Task Enabled_MissingOrWrongKeyRemainsUnauthorized(string? suppliedKey)
        {
            var result = await RunPipeline(
                operatorEnabled: true,
                path: "/api/operator/jobs",
                suppliedKey: suppliedKey);

            Assert.Equal(StatusCodes.Status401Unauthorized, result.StatusCode);
            Assert.False(result.TerminalCalled);
        }

        [Fact]
        public async Task Enabled_ValidKeyReachesTerminalSuccess()
        {
            var result = await RunPipeline(
                operatorEnabled: true,
                path: "/api/operator/overview",
                suppliedKey: "secret");

            Assert.Equal(StatusCodes.Status200OK, result.StatusCode);
            Assert.True(result.TerminalCalled);
        }

        [Fact]
        public async Task Enabled_DuplicateKeyHeadersRemainUnauthorized()
        {
            var result = await RunPipeline(
                operatorEnabled: true,
                path: "/api/operator/jobs",
                suppliedKey: "secret",
                duplicateKey: true);

            Assert.Equal(StatusCodes.Status401Unauthorized, result.StatusCode);
            Assert.False(result.TerminalCalled);
        }

        [Theory]
        [InlineData("/api/jobs")]
        [InlineData("/api/operatorial")]
        [InlineData("/operatorial")]
        public async Task FlagOff_NonOperatorRoutesKeepExistingAuthentication(string path)
        {
            var result = await RunPipeline(
                operatorEnabled: false,
                path: path,
                suppliedKey: null);

            Assert.Equal(StatusCodes.Status401Unauthorized, result.StatusCode);
            Assert.False(result.TerminalCalled);
        }

        [Fact]
        public async Task FlagOff_NonOperatorValidKeyStillReachesTerminal()
        {
            var result = await RunPipeline(
                operatorEnabled: false,
                path: "/api/jobs",
                suppliedKey: "secret");

            Assert.Equal(StatusCodes.Status200OK, result.StatusCode);
            Assert.True(result.TerminalCalled);
        }

        private static async Task<(int StatusCode, bool TerminalCalled)> RunPipeline(
            bool operatorEnabled,
            string path,
            string? suppliedKey,
            bool duplicateKey = false)
        {
            string? previousEnvironmentKey = Environment.GetEnvironmentVariable("JOBRUNNER_API_KEY");
            try
            {
                Environment.SetEnvironmentVariable("JOBRUNNER_API_KEY", "secret");
                IConfiguration configuration = new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["OperatorUi:Enabled"] = operatorEnabled ? "true" : "false",
                        ["ApiKey"] = "secret"
                    })
                    .Build();

                using var services = new ServiceCollection()
                    .AddSingleton<IConfiguration>(configuration)
                    .AddLogging()
                    .BuildServiceProvider();

                var context = new DefaultHttpContext
                {
                    RequestServices = services
                };
                context.Request.Path = path;
                if (suppliedKey != null)
                {
                    string key = suppliedKey;
                    context.Request.Headers["ApiKey"] = duplicateKey
                        ? new StringValues(new[] { key, key })
                        : new StringValues(key);
                }

                bool terminalCalled = false;
                RequestDelegate terminal = terminalContext =>
                {
                    terminalCalled = true;
                    terminalContext.Response.StatusCode = StatusCodes.Status200OK;
                    return Task.CompletedTask;
                };

                // Evidence API routes pass through proxy authentication, so their
                // effective production order is the flag, then the existing API key.
                var apiKeyMiddleware = new ApiKeyMiddleware(terminal);
                var operatorMiddleware = new OperatorUiMiddleware(
                    apiKeyMiddleware.InvokeAsync,
                    configuration);

                await operatorMiddleware.InvokeAsync(context);
                return (context.Response.StatusCode, terminalCalled);
            }
            finally
            {
                Environment.SetEnvironmentVariable("JOBRUNNER_API_KEY", previousEnvironmentKey);
            }
        }
    }
}
