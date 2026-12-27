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

    /// <summary>Read-only Quartz schedule evidence, separate from job ledger rows.</summary>
    public sealed class OperatorScheduleResponse
    {
        public DateTimeOffset GeneratedAtUtc { get; set; }
        public string DisplayTimeZone { get; set; } = "UTC";
        public bool SchedulerStarted { get; set; }
        public string SchedulerStatus { get; set; } = "Unknown";
        public string? SchedulerMessage { get; set; }
        public int RegisteredScheduleCount { get; set; }
        public IReadOnlyList<OperatorScheduleEvidence> Items { get; set; } = Array.Empty<OperatorScheduleEvidence>();
    }

    /// <summary>
    /// Schedule metadata with fail-closed evidence labels. No job payload or mutation
    /// contract is implied by a Quartz registration.
    /// </summary>
    public sealed class OperatorScheduleEvidence
    {
        public string JobType { get; set; } = string.Empty;
        public string TriggerId { get; set; } = string.Empty;
        public string? TriggerGroup { get; set; }
        public string? RegisteredCronExpression { get; set; }
        public string EvidenceStatus { get; set; } = "Unknown";
        public string EvidenceMessage { get; set; } = "No trigger metadata has been read.";
        public string? TriggerType { get; set; }
        public string? CronExpression { get; set; }
        public string? TriggerTimeZone { get; set; }
        public TimeSpan? RepeatInterval { get; set; }
        public int? RepeatCount { get; set; }
        public DateTimeOffset? NextFireAtUtc { get; set; }
        public DateTimeOffset? NextFireAtDisplay { get; set; }
        public DateTimeOffset? PreviousFireAtUtc { get; set; }
        public DateTimeOffset? LastOutcomeAtUtc { get; set; }
        public string OutcomeEvidence { get; set; } = "UNKNOWN: no ledger row is joined to this Quartz registration.";
        public string ExecutionEvidence { get; set; } = "UNKNOWN: registration is not proof of an execution.";
        public string MisfireEvidence { get; set; } = "UNKNOWN: misfire behavior has not been verified in this slice.";
        public string OverlapEvidence { get; set; } = "UNKNOWN: overlap behavior has not been verified in this slice.";
        public string EditingStatus { get; set; } = "PROPOSED: schedule editing is disabled.";
    }
}
