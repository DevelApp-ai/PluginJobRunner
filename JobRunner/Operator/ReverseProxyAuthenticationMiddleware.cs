using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using System;
using System.Net;
using System.Security.Claims;
using System.Threading.Tasks;

namespace JobRunner.Operator
{
    /// <summary>
    /// Validates the trusted reverse-proxy identity for operator shell routes only.
    /// Evidence APIs and all pre-existing API routes continue through the unchanged
    /// ApiKeyMiddleware. The direct remote IP, never X-Forwarded-For, proves the proxy.
    /// </summary>
    public sealed class ReverseProxyAuthenticationMiddleware
    {
        public const string IdentityHeaderName = "X-Operator-User";
        public const string AuthenticationModeKey = "OperatorUi:AuthenticationMode";
        public const string TrustedProxyAddressesKey = "OperatorUi:ReverseProxy:TrustedProxyAddresses";

        private const string ExpectedMode = "ReverseProxy";
        private const int MaximumIdentityLength = 256;

        private readonly RequestDelegate _next;
        private readonly IConfiguration _configuration;

        public ReverseProxyAuthenticationMiddleware(RequestDelegate next, IConfiguration configuration)
        {
            _next = next;
            _configuration = configuration;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            if (!OperatorRoutePatterns.IsShell(context.Request.Path))
            {
                await _next(context);
                return;
            }

            if (!string.Equals(
                    _configuration[AuthenticationModeKey],
                    ExpectedMode,
                    StringComparison.Ordinal))
            {
                await Reject(context, StatusCodes.Status500InternalServerError);
                return;
            }

            string[] configuredAddresses = _configuration
                .GetSection(TrustedProxyAddressesKey)
                .Get<string[]>() ?? Array.Empty<string>();
            if (configuredAddresses.Length == 0)
            {
                await Reject(context, StatusCodes.Status401Unauthorized);
                return;
            }

            IPAddress? remoteAddress = context.Connection.RemoteIpAddress;
            IPAddress? normalizedRemote = remoteAddress == null ? null : Normalize(remoteAddress);
            bool trustedProxy = false;

            // Parse every entry even after a match. One malformed entry fails the
            // whole configuration instead of being silently ignored.
            foreach (string entry in configuredAddresses)
            {
                if (!IPAddress.TryParse(entry?.Trim(), out IPAddress? trustedAddress))
                {
                    await Reject(context, StatusCodes.Status500InternalServerError);
                    return;
                }

                if (normalizedRemote != null && normalizedRemote.Equals(Normalize(trustedAddress!)))
                {
                    trustedProxy = true;
                }
            }

            if (!trustedProxy)
            {
                await Reject(context, StatusCodes.Status401Unauthorized);
                return;
            }

            if (!context.Request.Headers.TryGetValue(IdentityHeaderName, out var headerValues)
                || headerValues.Count != 1)
            {
                await Reject(context, StatusCodes.Status401Unauthorized);
                return;
            }

            string? identity = headerValues[0];
            if (!IsValidIdentity(identity))
            {
                await Reject(context, StatusCodes.Status401Unauthorized);
                return;
            }

            var claimsIdentity = new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.Name, identity!) },
                ExpectedMode);
            context.User = new ClaimsPrincipal(claimsIdentity);

            // ApiKeyMiddleware still runs next in Startup. A trusted identity never
            // substitutes for the existing API key on shell or evidence API routes.
            await _next(context);
        }

        private static bool IsValidIdentity(string? identity)
        {
            if (identity == null || string.IsNullOrWhiteSpace(identity) || identity.Length > MaximumIdentityLength)
            {
                return false;
            }

            if (!string.Equals(identity, identity.Trim(), StringComparison.Ordinal))
            {
                return false;
            }

            foreach (char character in identity)
            {
                if (char.IsControl(character) || character == ',')
                {
                    return false;
                }
            }

            return true;
        }

        private static IPAddress Normalize(IPAddress address)
        {
            return address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        }

        private static async Task Reject(HttpContext context, int statusCode)
        {
            context.Response.StatusCode = statusCode;
            context.Response.Headers["Cache-Control"] = "no-store";
            context.Response.ContentType = "text/plain; charset=utf-8";
            await context.Response.WriteAsync("Operator authentication failed.");
        }
    }
}
