using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

namespace JobRunner.ApiSecurity
{
    /// <summary>
    /// Middleware that requires a valid ApiKey header on every request.
    ///
    /// Kubernetes liveness/readiness probes cannot authenticate, so the health
    /// endpoints (/health, /health/live, /health/ready) can be exempted from
    /// the key check. The exemption is opt-in and DEFAULT-OFF (org G4): set
    /// "ApiSecurity:AllowAnonymousHealthProbes" to true (config file or
    /// ApiSecurity__AllowAnonymousHealthProbes environment variable) or the
    /// JOBRUNNER_ALLOW_ANONYMOUS_HEALTH_PROBES environment variable to "true"/"1".
    /// </summary>
    public class ApiKeyMiddleware
    {
        private readonly RequestDelegate _next;
        private const string APIKEYNAME = "ApiKey";
        private const string APIKEY_ENV_VAR = "JOBRUNNER_API_KEY";
        private const string PROBE_EXEMPTION_CONFIG_KEY = "ApiSecurity:AllowAnonymousHealthProbes";
        private const string PROBE_EXEMPTION_ENV_VAR = "JOBRUNNER_ALLOW_ANONYMOUS_HEALTH_PROBES";

        public ApiKeyMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            // Kubernetes probes cannot send an ApiKey header; exempt the health
            // endpoints from the key check when the opt-in flag is enabled.
            if (IsExemptHealthProbe(context))
            {
                await _next(context);
                return;
            }

            // Require exactly one nonempty API key header value so duplicate
            // credentials fail closed before comparison.
            if (!context.Request.Headers.TryGetValue(APIKEYNAME, out var extractedApiKey))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsync("Api Key was not provided.");
                return;
            }

            if (extractedApiKey.Count != 1 || string.IsNullOrEmpty(extractedApiKey[0]))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsync("Unauthorized client.");
                return;
            }

            string presentedApiKey = extractedApiKey[0]!;

            // Get API key from environment variable (more secure than appsettings)
            var appSettings = context.RequestServices.GetRequiredService<IConfiguration>();
            var logger = context.RequestServices.GetRequiredService<ILogger<ApiKeyMiddleware>>();

            // Try environment variable first, then fall back to configuration
            var apiKey = Environment.GetEnvironmentVariable(APIKEY_ENV_VAR);
            if (string.IsNullOrEmpty(apiKey))
            {
                apiKey = appSettings.GetValue<string>(APIKEYNAME);
            }

            // Validate API key
            if (string.IsNullOrEmpty(apiKey))
            {
                logger.LogError("API key is not configured. Set {EnvVar} environment variable or {ConfigKey} in configuration.",
                    APIKEY_ENV_VAR, APIKEYNAME);
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                await context.Response.WriteAsync("Server configuration error.");
                return;
            }

            if (!apiKey.Equals(presentedApiKey, StringComparison.Ordinal))
            {
                logger.LogWarning("Unauthorized access attempt with invalid API key");
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await context.Response.WriteAsync("Unauthorized client.");
                return;
            }

            await _next(context);
        }

        /// <summary>
        /// True when the request targets a health endpoint and the (default-off)
        /// anonymous-probe exemption is enabled via configuration or environment.
        /// </summary>
        private static bool IsExemptHealthProbe(HttpContext context)
        {
            if (!context.Request.Path.StartsWithSegments("/health"))
            {
                return false;
            }

            var config = context.RequestServices.GetRequiredService<IConfiguration>();
            if (config.GetValue<bool?>(PROBE_EXEMPTION_CONFIG_KEY) == true)
            {
                return true;
            }

            var envValue = Environment.GetEnvironmentVariable(PROBE_EXEMPTION_ENV_VAR);
            return string.Equals(envValue, "true", StringComparison.OrdinalIgnoreCase)
                || envValue == "1";
        }
    }
}
