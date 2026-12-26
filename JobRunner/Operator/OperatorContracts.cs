using JobExecutorModel;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using System;
using System.Collections.Generic;

namespace JobRunner.Operator
{
    /// <summary>Common job evidence exposed by both list and detail responses.</summary>
    public class OperatorJobEvidence
    {
        public int JobId { get; set; }
        public DateTime Enqueued { get; set; }
        public TimeSpan JobExecutionDuration { get; set; }
        public JobStatus JobStatus { get; set; }
        public string? JobExecutor { get; set; }
        public string? JobExecutionMessage { get; set; }
        public string? CorrelationId { get; set; }
        public string? EmittedBy { get; set; }
        public string? TriggerId { get; set; }
        public string? TriggerExpression { get; set; }
        public DateTime? NextFireAtUtc { get; set; }
        public DateTime? LastOutcomeAtUtc { get; set; }
    }

    /// <summary>List item. JobData is deliberately not part of this contract.</summary>
    public sealed class OperatorJobListItem : OperatorJobEvidence
    {
    }

    /// <summary>Authenticated detail response with the raw job payload.</summary>
    public sealed class OperatorJobDetail : OperatorJobEvidence
    {
        public string? JobData { get; set; }
    }

    public sealed class OperatorJobPageResponse
    {
        public IReadOnlyList<OperatorJobListItem> Items { get; set; } = Array.Empty<OperatorJobListItem>();
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public bool HasPrevious { get; set; }
        public bool HasNext { get; set; }
    }

    public sealed class OperatorOverviewResponse
    {
        public DateTimeOffset GeneratedAtUtc { get; set; }
        public OperatorHealthGroup Aggregate { get; set; } = new OperatorHealthGroup();
        public OperatorHealthGroup Liveness { get; set; } = new OperatorHealthGroup();
        public OperatorHealthGroup Readiness { get; set; } = new OperatorHealthGroup();
    }

    public sealed class OperatorHealthGroup
    {
        public HealthStatus Status { get; set; }
        public TimeSpan TotalDuration { get; set; }
        public string? Description { get; set; }
        public IReadOnlyList<OperatorHealthEntry> Entries { get; set; } = Array.Empty<OperatorHealthEntry>();
    }

    public sealed class OperatorHealthEntry
    {
        public string Name { get; set; } = string.Empty;
        public HealthStatus Status { get; set; }
        public IReadOnlyList<string> Tags { get; set; } = Array.Empty<string>();
        public string? Description { get; set; }
        public IReadOnlyDictionary<string, object> Data { get; set; } = new Dictionary<string, object>();
        public TimeSpan Duration { get; set; }
        public OperatorExceptionEvidence? Exception { get; set; }
    }

    public sealed class OperatorExceptionEvidence
    {
        public string Type { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? StackTrace { get; set; }
    }
}
