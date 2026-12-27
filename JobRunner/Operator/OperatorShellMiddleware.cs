using Microsoft.AspNetCore.Http;
using System;
using System.Text;
using System.Threading.Tasks;

namespace JobRunner.Operator
{
    /// <summary>
    /// Serves the read-only A shell after the feature-flag, trusted-proxy,
    /// API-key and rate-limit middleware have succeeded.
    /// </summary>
    public sealed class OperatorShellMiddleware
    {
        private const string SecurityPolicy =
            "default-src 'self'; script-src 'self'; style-src 'self'; connect-src 'self'; " +
            "img-src 'self' data:; object-src 'none'; base-uri 'none'; " +
            "form-action 'none'; frame-ancestors 'none'";

        private static readonly byte[] HtmlPayload = Encoding.UTF8.GetBytes(OperatorShellContent.Html);
        private static readonly byte[] CssPayload = Encoding.UTF8.GetBytes(OperatorShellContent.Css);
        private static readonly byte[] JavaScriptPayload = Encoding.UTF8.GetBytes(OperatorShellContent.JavaScript);

        private readonly RequestDelegate _next;

        public OperatorShellMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            PathString path = context.Request.Path;
            if (!OperatorRoutePatterns.IsShell(path))
            {
                await _next(context);
                return;
            }

            byte[] payload;
            string contentType;
            if (IsPath(path, "/operator") || IsPath(path, "/operator/"))
            {
                payload = HtmlPayload;
                contentType = "text/html; charset=utf-8";
            }
            else if (IsPath(path, "/operator/assets/operator.css"))
            {
                payload = CssPayload;
                contentType = "text/css; charset=utf-8";
            }
            else if (IsPath(path, "/operator/assets/operator.js"))
            {
                payload = JavaScriptPayload;
                contentType = "text/javascript; charset=utf-8";
            }
            else
            {
                // Login, logout and every unknown shell route remain proxy-owned
                // or nonexistent. The application does not expose a second auth flow.
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            if (!HttpMethods.IsGet(context.Request.Method)
                && !HttpMethods.IsHead(context.Request.Method))
            {
                context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
                context.Response.Headers["Allow"] = "GET, HEAD";
                return;
            }

            context.Response.StatusCode = StatusCodes.Status200OK;
            context.Response.ContentType = contentType;
            context.Response.ContentLength = payload.Length;
            context.Response.Headers["Cache-Control"] = "no-store";
            context.Response.Headers["Content-Security-Policy"] = SecurityPolicy;
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            context.Response.Headers["X-Frame-Options"] = "DENY";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";

            if (HttpMethods.IsHead(context.Request.Method))
            {
                return;
            }

            await context.Response.Body.WriteAsync(payload, context.RequestAborted);
        }

        private static bool IsPath(PathString path, string expected)
        {
            return string.Equals(path.Value, expected, StringComparison.OrdinalIgnoreCase);
        }
    }
}
