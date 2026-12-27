using JobExecutorModel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace JobRunner.Operator
{
    /// <summary>
    /// Default-off, read-only operator evidence. Browser shell authentication is
    /// handled by the operator middleware pipeline. Mutating controls remain outside
    /// these endpoints.
    /// </summary>
    [Route("api/operator")]
    [ApiController]
    public sealed class OperatorController : ControllerBase
    {
        private const int MaximumPage = 1_000_000;
        private const int MaximumPageSize = 200;

        private readonly JobDbContext _context;
        private readonly HealthCheckService _healthCheckService;
        private readonly IOptions<HealthCheckServiceOptions> _healthOptions;

        public OperatorController(
            JobDbContext context,
            HealthCheckService healthCheckService,
            IOptions<HealthCheckServiceOptions> healthOptions)
        {
            _context = context;
            _healthCheckService = healthCheckService;
            _healthOptions = healthOptions;
        }

        [HttpGet("overview")]
        public async Task<ActionResult<OperatorOverviewResponse>> GetOverview(CancellationToken cancellationToken)
        {
            HealthReport report = await _healthCheckService.CheckHealthAsync(cancellationToken);
            Dictionary<string, string[]> tagsByName = _healthOptions.Value.Registrations
                .GroupBy(registration => registration.Name, StringComparer.Ordinal)
                .ToDictionary(
                    group => group.Key,
                    group => group.First().Tags.ToArray(),
                    StringComparer.Ordinal);

            List<OperatorHealthEntry> entries = report.Entries
                .Select(pair => MapHealthEntry(pair.Key, pair.Value, tagsByName))
                .ToList();

            return Ok(new OperatorOverviewResponse
            {
                GeneratedAtUtc = DateTimeOffset.UtcNow,
                Aggregate = new OperatorHealthGroup
                {
                    Status = report.Status,
                    TotalDuration = report.TotalDuration,
                    Entries = entries
                },
                Liveness = MapGroup(entries.Where(entry => entry.Tags.Contains("live")), "live"),
                Readiness = MapGroup(entries.Where(entry => entry.Tags.Contains("ready")), "ready")
            });
        }

        [HttpGet("jobs")]
        public async Task<ActionResult<OperatorJobPageResponse>> GetJobs(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50,
            [FromQuery] string? correlationId = null,
            [FromQuery] string? triggerId = null,
            [FromQuery] string? emittedBy = null,
            [FromQuery] string? executor = null,
            [FromQuery] JobStatus? jobStatus = null,
            CancellationToken cancellationToken = default)
        {
            if (page < 1 || page > MaximumPage)
            {
                return BadRequest(Problem("page must be between 1 and " + MaximumPage + "."));
            }

            if (pageSize < 1 || pageSize > MaximumPageSize)
            {
                return BadRequest(Problem("pageSize must be between 1 and " + MaximumPageSize + "."));
            }

            if (jobStatus.HasValue && !Enum.IsDefined(typeof(JobStatus), jobStatus.Value))
            {
                return BadRequest(Problem("jobStatus must be a defined JobStatus value."));
            }

            ProblemDetails? filterProblem =
                ValidateFilter(correlationId, 128, nameof(correlationId))
                ?? ValidateFilter(triggerId, 450, nameof(triggerId))
                ?? ValidateFilter(emittedBy, 256, nameof(emittedBy))
                ?? ValidateFilter(executor, 256, nameof(executor));
            if (filterProblem != null)
            {
                return BadRequest(filterProblem);
            }

            IQueryable<Job> query = _context.Job.AsNoTracking();
            if (correlationId != null)
            {
                query = query.Where(job => job.CorrelationId == correlationId);
            }

            if (triggerId != null)
            {
                query = query.Where(job => job.TriggerId == triggerId);
            }

            if (emittedBy != null)
            {
                query = query.Where(job => job.EmittedBy == emittedBy);
            }

            if (executor != null)
            {
                query = query.Where(job => job.JobExecutor == executor);
            }

            if (jobStatus.HasValue)
            {
                JobStatus status = jobStatus.Value;
                query = query.Where(job => job.JobStatus == status);
            }

            int totalCount = await query.CountAsync(cancellationToken);
            List<Job> jobs = await query
                .OrderByDescending(job => job.Enqueued)
                .ThenByDescending(job => job.JobId)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(cancellationToken);

            int totalPages = totalCount == 0
                ? 0
                : (int)Math.Ceiling(totalCount / (double)pageSize);

            return Ok(new OperatorJobPageResponse
            {
                Items = jobs.Select(job => MapJob<OperatorJobListItem>(job)).ToList(),
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount,
                TotalPages = totalPages,
                HasPrevious = page > 1 && totalPages > 0,
                HasNext = page < totalPages
            });
        }

        [HttpGet("jobs/{id:int}")]
        public async Task<ActionResult<OperatorJobDetail>> GetJob(
            int id,
            CancellationToken cancellationToken)
        {
            if (id <= 0)
            {
                return BadRequest(Problem("id must be greater than zero."));
            }

            Job? job = await _context.Job
                .AsNoTracking()
                .FirstOrDefaultAsync(candidate => candidate.JobId == id, cancellationToken);
            if (job == null)
            {
                return NotFound();
            }

            return Ok(MapJob<OperatorJobDetail>(job));
        }

        private static T MapJob<T>(Job job) where T : OperatorJobEvidence, new()
        {
            var result = new T
            {
                JobId = job.JobId,
                Enqueued = job.Enqueued,
                JobExecutionDuration = job.JobExecutionDuration,
                JobStatus = job.JobStatus,
                JobExecutor = job.JobExecutor,
                JobExecutionMessage = job.JobExecutionMessage,
                CorrelationId = job.CorrelationId,
                EmittedBy = job.EmittedBy,
                TriggerId = job.TriggerId,
                TriggerExpression = job.TriggerExpression,
                NextFireAtUtc = job.NextFireAtUtc,
                LastOutcomeAtUtc = job.LastOutcomeAtUtc
            };

            if (result is OperatorJobDetail detail)
            {
                detail.JobData = job.JobData;
            }

            return result;
        }

        private static OperatorHealthEntry MapHealthEntry(
            string name,
            HealthReportEntry entry,
            IReadOnlyDictionary<string, string[]> tagsByName)
        {
            return new OperatorHealthEntry
            {
                Name = name,
                Status = entry.Status,
                Tags = tagsByName.TryGetValue(name, out string[]? tags)
                    ? tags
                    : Array.Empty<string>(),
                Description = entry.Description,
                Data = entry.Data,
                Duration = entry.Duration,
                Exception = entry.Exception == null
                    ? null
                    : new OperatorExceptionEvidence
                    {
                        Type = entry.Exception.GetType().FullName ?? entry.Exception.GetType().Name,
                        Message = entry.Exception.Message,
                        StackTrace = entry.Exception.StackTrace
                    }
            };
        }

        private static OperatorHealthGroup MapGroup(IEnumerable<OperatorHealthEntry> source, string groupName)
        {
            List<OperatorHealthEntry> entries = source.ToList();
            HealthStatus status = HealthStatus.Degraded;
            if (entries.Count > 0)
            {
                status = entries.Any(entry => entry.Status == HealthStatus.Unhealthy)
                    ? HealthStatus.Unhealthy
                    : entries.Any(entry => entry.Status == HealthStatus.Degraded)
                        ? HealthStatus.Degraded
                        : HealthStatus.Healthy;
            }

            return new OperatorHealthGroup
            {
                Status = status,
                TotalDuration = TimeSpan.FromTicks(entries.Sum(entry => entry.Duration.Ticks)),
                Description = entries.Count == 0
                    ? "No health checks are registered for the " + groupName + " group."
                    : null,
                Entries = entries
            };
        }

        private static ProblemDetails? ValidateFilter(string? value, int maximumLength, string name)
        {
            if (value == null)
            {
                return null;
            }

            return string.IsNullOrWhiteSpace(value) || value.Length > maximumLength
                ? Problem(name + " must be non-blank and at most " + maximumLength + " characters.")
                : null;
        }

        private static ProblemDetails Problem(string detail)
        {
            return new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Invalid operator query",
                Detail = detail
            };
        }
    }
}
