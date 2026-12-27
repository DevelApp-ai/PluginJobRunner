using JobRunner.Operator;
using Microsoft.AspNetCore.Http;
using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Xunit;

namespace JobExecutorTest
{
    public sealed class OperatorShellMiddlewareTests
    {
        [Theory]
        [InlineData("/operator")]
        [InlineData("/operator/")]
        public async Task GetShell_ReturnsReadOnlyHtmlWithSecurityHeaders(string path)
        {
            var result = await RunShell(HttpMethods.Get, path);

            Assert.Equal(StatusCodes.Status200OK, result.Context.Response.StatusCode);
            Assert.False(result.TerminalCalled);
            Assert.StartsWith("text/html", result.Context.Response.ContentType);
            Assert.True(result.Context.Response.ContentLength > 0);
            AssertSecurityHeaders(result.Context);
            Assert.Contains("PluginJobRunner", result.Body);
            Assert.Contains("CURRENT", result.Body);
            Assert.Contains("PROPOSED", result.Body);
        }

        [Fact]
        public async Task HeadShell_ReturnsHeadersWithoutABody()
        {
            var result = await RunShell(HttpMethods.Head, "/operator");

            Assert.Equal(StatusCodes.Status200OK, result.Context.Response.StatusCode);
            Assert.True(result.Context.Response.ContentLength > 0);
            Assert.Equal(string.Empty, result.Body);
            Assert.False(result.TerminalCalled);
            AssertSecurityHeaders(result.Context);
        }

        [Theory]
        [InlineData("/operator/assets/operator.css", "text/css", ".health-grid")]
        [InlineData("/operator/assets/operator.js", "text/javascript", "/api/operator/overview")]
        public async Task GetAssets_ReturnsExpectedContentTypeAndContent(
            string path,
            string expectedContentType,
            string expectedText)
        {
            var result = await RunShell(HttpMethods.Get, path);

            Assert.Equal(StatusCodes.Status200OK, result.Context.Response.StatusCode);
            Assert.StartsWith(expectedContentType, result.Context.Response.ContentType);
            Assert.Contains(expectedText, result.Body);
            Assert.False(result.TerminalCalled);
            AssertSecurityHeaders(result.Context);
        }

        [Theory]
        [InlineData("/operator/login")]
        [InlineData("/operator/logout")]
        [InlineData("/operator/unknown")]
        [InlineData("/operator/assets/missing.js")]
        public async Task UnknownAndApplicationAuthRoutes_Return404(string path)
        {
            var result = await RunShell(HttpMethods.Get, path);

            Assert.Equal(StatusCodes.Status404NotFound, result.Context.Response.StatusCode);
            Assert.False(result.TerminalCalled);
        }

        [Theory]
        [InlineData("POST")]
        [InlineData("PUT")]
        [InlineData("PATCH")]
        [InlineData("DELETE")]
        public async Task MutationMethods_Return405AndAllowOnlyGetAndHead(string method)
        {
            var result = await RunShell(method, "/operator");

            Assert.Equal(StatusCodes.Status405MethodNotAllowed, result.Context.Response.StatusCode);
            Assert.Equal("GET, HEAD", result.Context.Response.Headers["Allow"].ToString());
            Assert.False(result.TerminalCalled);
        }

        [Fact]
        public async Task UnknownRoute_Returns404BeforeMethodHandling()
        {
            var result = await RunShell(HttpMethods.Post, "/operator/login");

            Assert.Equal(StatusCodes.Status404NotFound, result.Context.Response.StatusCode);
            Assert.False(result.TerminalCalled);
        }

        [Theory]
        [InlineData("/api/operator/overview")]
        [InlineData("/api/operator/schedules")]
        [InlineData("/api/jobs")]
        [InlineData("/operatorial")]
        public async Task NonShellRoutes_ContinueToTheNextMiddleware(string path)
        {
            var result = await RunShell(HttpMethods.Get, path);

            Assert.Equal(StatusCodes.Status200OK, result.Context.Response.StatusCode);
            Assert.True(result.TerminalCalled);
        }

        [Fact]
        public async Task ShellContract_HasRealEvidenceRegionsAndKeyboardAccessibleNativeControls()
        {
            var result = await RunShell(HttpMethods.Get, "/operator");

            Assert.Contains("class=\"skip-link\"", result.Body);
            Assert.Contains("id=\"main-content\" tabindex=\"-1\"", result.Body);
            Assert.Contains("<nav class=\"nav\" aria-label=\"Operator sections\">", result.Body);
            Assert.Contains("id=\"health\"", result.Body);
            Assert.Contains("id=\"exceptions\"", result.Body);
            Assert.Contains("id=\"selected-job\"", result.Body);
            Assert.Contains("aria-live=\"polite\"", result.Body);
            Assert.Contains("data-state=\"loading\"", result.Body);
            Assert.Contains("data-state=\"empty\"", result.Body);
            Assert.Contains("<button id=\"refresh\" type=\"button\">", result.Body);
            Assert.Contains("<button type=\"button\" disabled", result.Body);
            Assert.DoesNotContain("onclick=", result.Body);
            Assert.DoesNotContain("<script>", result.Body);
            Assert.DoesNotContain("style=", result.Body);
        }

        [Fact]
        public async Task ShellContract_JavaScriptLoadsAllStatesFromReadOnlySameOriginApis()
        {
            var result = await RunShell(HttpMethods.Get, "/operator/assets/operator.js");

            Assert.Contains("fetch(", result.Body);
            Assert.Contains("credentials: 'same-origin'", result.Body);
            Assert.Contains("cache: 'no-store'", result.Body);
            Assert.Contains("'/api/operator/overview'", result.Body);
            Assert.Contains("'/api/operator/jobs?page='", result.Body);
            Assert.Contains("'&pageSize=200&jobStatus=Failed'", result.Body);
            Assert.Contains("'/api/operator/jobs/'", result.Body);
            Assert.Contains("'loading'", result.Body);
            Assert.Contains("'empty'", result.Body);
            Assert.Contains("'error'", result.Body);
            Assert.Contains("'degraded'", result.Body);
            Assert.Contains("textContent", result.Body);
            Assert.Contains("replaceChildren", result.Body);
            Assert.Contains("hasPrevious", result.Body);
            Assert.Contains("hasNext", result.Body);
            Assert.DoesNotContain("method:", result.Body);
        }

        [Fact]
        public async Task ShellContract_JavaScriptHasNoCredentialStorageOrHtmlInjectionSinks()
        {
            var result = await RunShell(HttpMethods.Get, "/operator/assets/operator.js");

            Assert.DoesNotContain("innerHTML", result.Body);
            Assert.DoesNotContain("outerHTML", result.Body);
            Assert.DoesNotContain("insertAdjacentHTML", result.Body);
            Assert.DoesNotContain("document.write", result.Body);
            Assert.DoesNotContain("localStorage", result.Body);
            Assert.DoesNotContain("sessionStorage", result.Body);
            Assert.DoesNotContain("indexedDB", result.Body);
            Assert.DoesNotContain("ApiKey", result.Body);
            Assert.DoesNotContain("X-Operator-User", result.Body);
            Assert.DoesNotContain("Authorization", result.Body);
            Assert.DoesNotContain("eval(", result.Body);
            Assert.DoesNotContain("new Function", result.Body);
            Assert.DoesNotContain("http://", result.Body);
            Assert.DoesNotContain("https://", result.Body);
            Assert.DoesNotContain("jobData", result.Body);
        }

        [Fact]
        public async Task ShellContract_KeepsLedgerHealthAndProposedActionsDistinct()
        {
            var html = await RunShell(HttpMethods.Get, "/operator");
            var javaScript = await RunShell(HttpMethods.Get, "/operator/assets/operator.js");

            Assert.Contains("CURRENT ledger", html.Body);
            Assert.Contains("PROPOSED", html.Body);
            Assert.Contains("Mutation controls unavailable", html.Body);
            Assert.Contains("not a health verdict", html.Body);
            Assert.Contains("not a health verdict", javaScript.Body);
            Assert.Contains("No health entries were returned.", javaScript.Body);
            Assert.Contains("Health evidence is Degraded or incomplete.", javaScript.Body);
        }

        [Fact]
        public async Task ShellContract_LedgerHasLabeledFiltersAndDetailBeforeProposedActions()
        {
            var result = await RunShell(HttpMethods.Get, "/operator");

            Assert.Contains("id=\"ledger\"", result.Body);
            Assert.Contains("id=\"ledger-filters\"", result.Body);
            Assert.Contains("<label for=\"filter-correlation\">Correlation ID</label>", result.Body);
            Assert.Contains("<label for=\"filter-trigger\">Trigger ID</label>", result.Body);
            Assert.Contains("<label for=\"filter-emitted-by\">Emitted by</label>", result.Body);
            Assert.Contains("<label for=\"filter-executor\">Executor</label>", result.Body);
            Assert.Contains("<label for=\"filter-job-status\">Stored status</label>", result.Body);
            Assert.Contains("<option value=\"Pending\">Pending</option>", result.Body);
            Assert.Contains("<option value=\"Running\">Running</option>", result.Body);
            Assert.Contains("<option value=\"Success\">Success</option>", result.Body);
            Assert.Contains("<option value=\"Failed\">Failed</option>", result.Body);
            Assert.Contains("Pending, Running, Success and Failed are stored ledger values.", result.Body);
            Assert.Contains("not presented as a durable queue", result.Body);
            Assert.Contains("Raw JobExecutionMessage", result.Body);
            Assert.Contains("Delete row is a separate destructive action", result.Body);
            Assert.Contains("never labeled Abort", result.Body);

            int detailIndex = result.Body.IndexOf("id=\"selected-job\"", StringComparison.Ordinal);
            int proposedIndex = result.Body.IndexOf("aria-labelledby=\"proposed-title\"", StringComparison.Ordinal);
            Assert.True(detailIndex >= 0);
            Assert.True(proposedIndex > detailIndex);
        }

        [Fact]
        public async Task ShellContract_LedgerJavaScriptPreservesDeepLinksAndAccessiblePaging()
        {
            var result = await RunShell(HttpMethods.Get, "/operator/assets/operator.js");

            Assert.Contains("new URLSearchParams(window.location.search)", result.Body);
            Assert.Contains("window.history.pushState", result.Body);
            Assert.Contains("window.addEventListener('popstate', restoreLocation)", result.Body);
            Assert.Contains("params.set('job'", result.Body);
            Assert.Contains("appendLedgerFilters(params, state.ledger)", result.Body);
            Assert.Contains("async function loadLedger(moveFocus)", result.Body);
            Assert.Contains("serial !== state.ledgerSerial", result.Body);
            Assert.Contains("serial === state.selectionSerial", result.Body);
            Assert.Contains("header.setAttribute('scope', 'col')", result.Body);
            Assert.Contains("jobHeader.setAttribute('scope', 'row')", result.Body);
            Assert.Contains("scroll.setAttribute('role', 'region')", result.Body);
            Assert.Contains("scroll.setAttribute('aria-label', 'Job ledger table')", result.Body);
            Assert.Contains("'caption',", result.Body);
            Assert.Contains("previous.disabled = !(data.hasPrevious || currentPage > 1)", result.Body);
            Assert.Contains("No jobs match these filters on this page.", result.Body);
            Assert.Contains("Raw JobExecutionMessage", result.Body);
            Assert.Contains("credentials: 'same-origin'", result.Body);
            Assert.Contains("textContent", result.Body);
            Assert.DoesNotContain("innerHTML", result.Body);
            Assert.DoesNotContain("method:", result.Body);
        }

        [Fact]
        public async Task ShellContract_ScheduleObserverHasLabeledTimezoneAndDisabledEditing()
        {
            var result = await RunShell(HttpMethods.Get, "/operator");

            Assert.Contains("id=\"schedules\"", result.Body);
            Assert.Contains("<label for=\"schedule-timezone\">Display timezone</label>", result.Body);
            Assert.Contains("id=\"schedule-timezone\" name=\"displayTimeZone\" type=\"text\" maxlength=\"128\" value=\"UTC\" required", result.Body);
            Assert.Contains("id=\"schedule-editing\" type=\"button\" disabled", result.Body);
            Assert.Contains("Quartz registrations are not Job ledger rows.", result.Body);
            Assert.Contains("HelloWorldJob is logging-only", result.Body);
            Assert.Contains("Previous fire time is schedule metadata, not an execution outcome.", result.Body);
            Assert.Contains("Misfire and overlap behavior remain UNKNOWN.", result.Body);
            Assert.Contains("Registered cron text is identification only", result.Body);
        }

        [Fact]
        public async Task ShellContract_ScheduleJavaScriptUsesReadOnlyDeepLinksAndStaleResponseProtection()
        {
            var result = await RunShell(HttpMethods.Get, "/operator/assets/operator.js");

            Assert.Contains("async function loadSchedules(moveFocus)", result.Body);
            Assert.Contains("'/api/operator/schedules?displayTimeZone='", result.Body);
            Assert.Contains("params.set('scheduleTimeZone', state.scheduleTimeZone)", result.Body);
            Assert.Contains("serial !== state.scheduleSerial", result.Body);
            Assert.Contains("new Intl.DateTimeFormat", result.Body);
            Assert.Contains("schedule.nextFireAtDisplay", result.Body);
            Assert.Contains("schedule.executionEvidence", result.Body);
            Assert.Contains("No trigger metadata is claimed while scheduler evidence is unavailable.", result.Body);
            Assert.Contains("window.addEventListener('popstate', restoreLocation)", result.Body);
            Assert.Contains("credentials: 'same-origin'", result.Body);
            Assert.DoesNotContain("method:", result.Body);
            Assert.DoesNotContain("jobData", result.Body);
            Assert.DoesNotContain("innerHTML", result.Body);
        }

        private static void AssertSecurityHeaders(HttpContext context)
        {
            Assert.Equal("no-store", context.Response.Headers["Cache-Control"].ToString());
            Assert.Equal("nosniff", context.Response.Headers["X-Content-Type-Options"].ToString());
            Assert.Equal("DENY", context.Response.Headers["X-Frame-Options"].ToString());
            Assert.Equal("no-referrer", context.Response.Headers["Referrer-Policy"].ToString());
            string policy = context.Response.Headers["Content-Security-Policy"].ToString();
            Assert.Contains("default-src 'self'", policy);
            Assert.Contains("script-src 'self'", policy);
            Assert.Contains("connect-src 'self'", policy);
            Assert.Contains("object-src 'none'", policy);
            Assert.Contains("frame-ancestors 'none'", policy);
        }

        private static async Task<ShellResult> RunShell(string method, string path)
        {
            var context = new DefaultHttpContext();
            context.Request.Method = method;
            context.Request.Path = path;
            context.Response.Body = new MemoryStream();

            bool terminalCalled = false;
            RequestDelegate terminal = terminalContext =>
            {
                terminalCalled = true;
                terminalContext.Response.StatusCode = StatusCodes.Status200OK;
                return Task.CompletedTask;
            };
            var middleware = new OperatorShellMiddleware(terminal);

            await middleware.InvokeAsync(context);

            string body = Encoding.UTF8.GetString(((MemoryStream)context.Response.Body).ToArray());
            return new ShellResult(context, terminalCalled, body);
        }

        private sealed record ShellResult(
            DefaultHttpContext Context,
            bool TerminalCalled,
            string Body);
    }
}
