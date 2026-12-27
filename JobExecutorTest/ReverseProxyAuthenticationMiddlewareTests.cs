using JobRunner.ApiSecurity;
using JobRunner.Operator;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using System;
using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;
using Xunit;

namespace JobExecutorTest
{
    [Collection("Operator API tests")]
    public sealed class ReverseProxyAuthenticationMiddlewareTests
    {
        [Theory]
        [InlineData("10.0.0.8", "10.0.0.8")]
        [InlineData("::ffff:10.0.0.8", "10.0.0.8")]
        [InlineData("2001:db8::1", "2001:db8::1")]
        public async Task TrustedProxy_ValidIdentityEstablishesClaims(
            string remoteAddress,
            string configuredAddress)
        {
            var result = await RunProxy(
                remoteAddress: remoteAddress,
                addresses: new[] { configuredAddress },
                identityValues: new[] { "alice" });

            Assert.Equal(StatusCodes.Status200OK, result.StatusCode);
            Assert.True(result.NextCalled);
            Assert.Equal("alice", result.UserName);
            Assert.Equal("ReverseProxy", result.AuthenticationType);
        }

        [Fact]
        public async Task TrustedProxy_CanMatchAnyExplicitlyConfiguredAddress()
        {
            var result = await RunProxy(
                remoteAddress: "10.0.0.9",
                addresses: new[] { "10.0.0.8", "10.0.0.9" },
                identityValues: new[] { "alice" });

            Assert.Equal(StatusCodes.Status200OK, result.StatusCode);
            Assert.True(result.NextCalled);
        }

        [Fact]
        public async Task SpoofedForwardedFor_DoesNotTrustAnUntrustedDirectPeer()
        {
            var result = await RunProxy(
                remoteAddress: "192.0.2.10",
                forwardedFor: "10.0.0.8",
                identityValues: new[] { "alice" });

            Assert.Equal(StatusCodes.Status401Unauthorized, result.StatusCode);
            Assert.False(result.NextCalled);
        }

        [Fact]
        public async Task MissingRemoteAddress_FailsClosed()
        {
            var result = await RunProxy(
                remoteAddress: null,
                identityValues: new[] { "alice" });

            Assert.Equal(StatusCodes.Status401Unauthorized, result.StatusCode);
            Assert.False(result.NextCalled);
        }

        [Fact]
        public async Task EmptyTrustedProxyConfiguration_FailsClosed()
        {
            var result = await RunProxy(
                addresses: Array.Empty<string>(),
                identityValues: new[] { "alice" });

            Assert.Equal(StatusCodes.Status401Unauthorized, result.StatusCode);
            Assert.False(result.NextCalled);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("Cookie")]
        [InlineData("reverseproxy")]
        public async Task MissingOrMalformedMode_Returns500(string? mode)
        {
            var result = await RunProxy(
                mode: mode,
                identityValues: new[] { "alice" });

            Assert.Equal(StatusCodes.Status500InternalServerError, result.StatusCode);
            Assert.False(result.NextCalled);
        }

        [Fact]
        public async Task MalformedAddress_Returns500EvenAfterAnEarlierMatch()
        {
            var result = await RunProxy(
                addresses: new[] { "10.0.0.8", "not-an-ip-address" },
                identityValues: new[] { "alice" });

            Assert.Equal(StatusCodes.Status500InternalServerError, result.StatusCode);
            Assert.False(result.NextCalled);
        }

        [Fact]
        public async Task MissingIdentity_FailsClosed()
        {
            var result = await RunProxy(identityValues: null);

            Assert.Equal(StatusCodes.Status401Unauthorized, result.StatusCode);
            Assert.False(result.NextCalled);
        }

        [Fact]
        public async Task DuplicateIdentityHeaders_FailClosed()
        {
            var result = await RunProxy(identityValues: new[] { "alice", "bob" });

            Assert.Equal(StatusCodes.Status401Unauthorized, result.StatusCode);
            Assert.False(result.NextCalled);
        }

        [Theory]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData(" alice")]
        [InlineData("alice ")]
        [InlineData("alice,bob")]
        [InlineData("alice\nbob")]
        [InlineData("alice\rbob")]
        public async Task InvalidIdentityValues_FailClosed(string identity)
        {
            var result = await RunProxy(identityValues: new[] { identity });

            Assert.Equal(StatusCodes.Status401Unauthorized, result.StatusCode);
            Assert.False(result.NextCalled);
        }

        [Fact]
        public async Task OverlongIdentity_FailsClosed()
        {
            var result = await RunProxy(identityValues: new[] { new string('x', 257) });

            Assert.Equal(StatusCodes.Status401Unauthorized, result.StatusCode);
            Assert.False(result.NextCalled);
        }

        [Theory]
        [InlineData("/api/operator/overview")]
        [InlineData("/api/jobs")]
        [InlineData("/operatorial")]
        public async Task NonShellRoutes_PassThroughWithoutProxyConfiguration(string path)
        {
            var result = await RunProxy(
                path: path,
                mode: null,
                addresses: Array.Empty<string>(),
                remoteAddress: null,
                identityValues: null);

            Assert.Equal(StatusCodes.Status200OK, result.StatusCode);
            Assert.True(result.NextCalled);
            Assert.Null(result.UserName);
        }

        [Theory]
        [InlineData(false, false, StatusCodes.Status401Unauthorized)]
        [InlineData(false, true, StatusCodes.Status401Unauthorized)]
        [InlineData(true, false, StatusCodes.Status401Unauthorized)]
        [InlineData(true, true, StatusCodes.Status200OK)]
        public async Task FullPipeline_ShellRequiresBothProxyIdentityAndApiKey(
            bool validIdentity,
            bool validKey,
            int expectedStatus)
        {
            var result = await RunFullPipeline(
                operatorEnabled: true,
                path: "/operator",
                identityValues: validIdentity ? new[] { "alice" } : null,
                apiKeyValues: validKey ? new[] { "secret" } : null);

            Assert.Equal(expectedStatus, result.StatusCode);
            Assert.False(result.TerminalCalled);
            if (expectedStatus == StatusCodes.Status200OK)
            {
                Assert.StartsWith("text/html", result.ContentType);
            }
        }

        [Fact]
        public async Task FullPipeline_WrongApiKeyRemainsUnauthorized()
        {
            var result = await RunFullPipeline(
                operatorEnabled: true,
                path: "/operator",
                identityValues: new[] { "alice" },
                apiKeyValues: new[] { "wrong" });

            Assert.Equal(StatusCodes.Status401Unauthorized, result.StatusCode);
            Assert.False(result.TerminalCalled);
        }

        [Fact]
        public async Task FullPipeline_DuplicateApiKeysRemainUnauthorized()
        {
            var result = await RunFullPipeline(
                operatorEnabled: true,
                path: "/operator",
                identityValues: new[] { "alice" },
                apiKeyValues: new[] { "secret", "secret" });

            Assert.Equal(StatusCodes.Status401Unauthorized, result.StatusCode);
            Assert.False(result.TerminalCalled);
        }

        [Theory]
        [InlineData(false, StatusCodes.Status401Unauthorized)]
        [InlineData(true, StatusCodes.Status200OK)]
        public async Task FullPipeline_EvidenceApiKeepsExistingKeyAuthWithoutProxyIdentity(
            bool validKey,
            int expectedStatus)
        {
            var result = await RunFullPipeline(
                operatorEnabled: true,
                path: "/api/operator/overview",
                mode: null,
                addresses: Array.Empty<string>(),
                remoteAddress: "192.0.2.10",
                identityValues: null,
                apiKeyValues: validKey ? new[] { "secret" } : null);

            Assert.Equal(expectedStatus, result.StatusCode);
            Assert.Equal(validKey, result.TerminalCalled);
        }

        [Fact]
        public async Task FullPipeline_FlagOffHidesShellBeforeEitherCredentialCheck()
        {
            var result = await RunFullPipeline(
                operatorEnabled: false,
                path: "/operator/login",
                identityValues: new[] { "alice" },
                apiKeyValues: new[] { "secret" });

            Assert.Equal(StatusCodes.Status404NotFound, result.StatusCode);
            Assert.False(result.TerminalCalled);
        }

        [Fact]
        public async Task FullPipeline_NonOperatorRouteIgnoresMalformedProxyConfiguration()
        {
            var result = await RunFullPipeline(
                operatorEnabled: true,
                path: "/api/jobs",
                mode: "broken",
                addresses: Array.Empty<string>(),
                remoteAddress: null,
                identityValues: null,
                apiKeyValues: new[] { "secret" });

            Assert.Equal(StatusCodes.Status200OK, result.StatusCode);
            Assert.True(result.TerminalCalled);
        }

        private static async Task<ProxyResult> RunProxy(
            string path = "/operator",
            string? mode = "ReverseProxy",
            string[]? addresses = null,
            string? remoteAddress = "10.0.0.8",
            string[]? identityValues = null,
            string? forwardedFor = null)
        {
            IConfiguration configuration = CreateConfiguration(mode, addresses);
            var context = new DefaultHttpContext();
            context.Request.Path = path;
            context.Connection.RemoteIpAddress = remoteAddress == null
                ? null
                : IPAddress.Parse(remoteAddress);
            if (identityValues != null)
            {
                context.Request.Headers[ReverseProxyAuthenticationMiddleware.IdentityHeaderName] =
                    new StringValues(identityValues);
            }
            if (forwardedFor != null)
            {
                context.Request.Headers["X-Forwarded-For"] = forwardedFor;
            }

            bool nextCalled = false;
            RequestDelegate next = terminalContext =>
            {
                nextCalled = true;
                terminalContext.Response.StatusCode = StatusCodes.Status200OK;
                return Task.CompletedTask;
            };
            var middleware = new ReverseProxyAuthenticationMiddleware(next, configuration);

            await middleware.InvokeAsync(context);

            return new ProxyResult(
                context.Response.StatusCode,
                nextCalled,
                context.User.Identity?.Name,
                context.User.Identity?.AuthenticationType);
        }

        private static async Task<PipelineResult> RunFullPipeline(
            bool operatorEnabled,
            string path,
            string? mode = "ReverseProxy",
            string[]? addresses = null,
            string? remoteAddress = "10.0.0.8",
            string[]? identityValues = null,
            string[]? apiKeyValues = null)
        {
            string? previousEnvironmentKey = Environment.GetEnvironmentVariable("JOBRUNNER_API_KEY");
            try
            {
                Environment.SetEnvironmentVariable("JOBRUNNER_API_KEY", "secret");
                var values = new Dictionary<string, string?>
                {
                    ["OperatorUi:Enabled"] = operatorEnabled ? "true" : "false",
                    ["ApiKey"] = "secret"
                };
                AddProxyConfiguration(values, mode, addresses);
                IConfiguration configuration = new ConfigurationBuilder()
                    .AddInMemoryCollection(values)
                    .Build();

                using var services = new ServiceCollection()
                    .AddSingleton(configuration)
                    .AddLogging()
                    .BuildServiceProvider();
                var context = new DefaultHttpContext { RequestServices = services };
                context.Request.Method = HttpMethods.Get;
                context.Request.Path = path;
                context.Connection.RemoteIpAddress = remoteAddress == null
                    ? null
                    : IPAddress.Parse(remoteAddress);
                if (identityValues != null)
                {
                    context.Request.Headers[ReverseProxyAuthenticationMiddleware.IdentityHeaderName] =
                        new StringValues(identityValues);
                }
                if (apiKeyValues != null)
                {
                    context.Request.Headers["ApiKey"] = new StringValues(apiKeyValues);
                }

                bool terminalCalled = false;
                RequestDelegate terminal = terminalContext =>
                {
                    terminalCalled = true;
                    terminalContext.Response.StatusCode = StatusCodes.Status200OK;
                    return Task.CompletedTask;
                };

                // Authentication-only pipeline. The production rate limiter remains
                // between ApiKeyMiddleware and OperatorShellMiddleware in Startup.
                var shell = new OperatorShellMiddleware(terminal);
                var apiKey = new ApiKeyMiddleware(shell.InvokeAsync);
                var proxy = new ReverseProxyAuthenticationMiddleware(apiKey.InvokeAsync, configuration);
                var flag = new OperatorUiMiddleware(proxy.InvokeAsync, configuration);

                await flag.InvokeAsync(context);
                return new PipelineResult(
                    context.Response.StatusCode,
                    terminalCalled,
                    context.Response.ContentType);
            }
            finally
            {
                Environment.SetEnvironmentVariable("JOBRUNNER_API_KEY", previousEnvironmentKey);
            }
        }

        private static IConfiguration CreateConfiguration(string? mode, string[]? addresses)
        {
            var values = new Dictionary<string, string?>();
            AddProxyConfiguration(values, mode, addresses);
            return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        }

        private static void AddProxyConfiguration(
            IDictionary<string, string?> values,
            string? mode,
            string[]? addresses)
        {
            if (mode != null)
            {
                values[ReverseProxyAuthenticationMiddleware.AuthenticationModeKey] = mode;
            }

            string[] configuredAddresses = addresses ?? new[] { "10.0.0.8" };
            for (int index = 0; index < configuredAddresses.Length; index += 1)
            {
                values[ReverseProxyAuthenticationMiddleware.TrustedProxyAddressesKey + ":" + index] =
                    configuredAddresses[index];
            }
        }

        private sealed record ProxyResult(
            int StatusCode,
            bool NextCalled,
            string? UserName,
            string? AuthenticationType);

        private sealed record PipelineResult(
            int StatusCode,
            bool TerminalCalled,
            string? ContentType);
    }
}
