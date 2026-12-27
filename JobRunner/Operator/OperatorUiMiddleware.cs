using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using System.Threading.Tasks;

namespace JobRunner.Operator
{
    /// <summary>Route families owned by the temporary operator UI.</summary>
    public static class OperatorRoutePatterns
    {
        public static bool IsEvidenceApi(PathString path) =>
            path.StartsWithSegments("/api/operator");

        public static bool IsShell(PathString path) =>
            path.StartsWithSegments("/operator");

        public static bool IsOperator(PathString path) =>
            IsEvidenceApi(path) || IsShell(path);
    }

    /// <summary>
    /// Hides every operator API and shell route unless the temporary OperatorUi flag is enabled.
    /// This runs before ApiKeyMiddleware so a disabled route is indistinguishable
    /// from a route that does not exist. Enabled routes continue through the
    /// existing API-key pipeline unchanged.
    /// </summary>
    public sealed class OperatorUiMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly IConfiguration _configuration;

        public OperatorUiMiddleware(RequestDelegate next, IConfiguration configuration)
        {
            _next = next;
            _configuration = configuration;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            if (OperatorRoutePatterns.IsOperator(context.Request.Path)
                && !_configuration.GetValue<bool>("OperatorUi:Enabled"))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            await _next(context);
        }
    }
}
