using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using System.Threading.Tasks;

namespace JobRunner.Operator
{
    /// <summary>
    /// Hides every operator route unless the temporary OperatorUi flag is enabled.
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
            if (context.Request.Path.StartsWithSegments("/api/operator")
                && !_configuration.GetValue<bool>("OperatorUi:Enabled"))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            await _next(context);
        }
    }
}
