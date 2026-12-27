using JobRunner.Quartz;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Quartz;
using JobSchedule = JobRunner.Quartz.JobSchedule;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace JobRunner.Operator
{
    /// <summary>
    /// Read-only Quartz registration and trigger evidence. Registration text is never
    /// substituted for missing trigger metadata, and no ledger outcome is inferred.
    /// </summary>
    [Route("api/operator")]
    [ApiController]
    public class OperatorScheduleController : ControllerBase
    {
        private const int MaximumTimeZoneLength = 128;

        private readonly ISchedulerFactory _schedulerFactory;
        private readonly IEnumerable<JobSchedule> _jobSchedules;

        public OperatorScheduleController(
            ISchedulerFactory schedulerFactory,
            IEnumerable<JobSchedule> jobSchedules)
        {
            _schedulerFactory = schedulerFactory;
            _jobSchedules = jobSchedules;
        }

        [HttpGet("schedules")]
        public async Task<ActionResult<OperatorScheduleResponse>> GetSchedules(
            [FromQuery] string? displayTimeZone = null,
            CancellationToken cancellationToken = default)
        {
            if (displayTimeZone != null &&
                (string.IsNullOrWhiteSpace(displayTimeZone) || displayTimeZone.Length > MaximumTimeZoneLength))
            {
                return BadRequest(Problem(
                    "displayTimeZone must be non-blank and at most " + MaximumTimeZoneLength + " characters."));
            }

            TimeZoneInfo displayZone = TimeZoneInfo.Utc;
            if (displayTimeZone != null)
            {
                try
                {
                    displayZone = ResolveDisplayTimeZone(displayTimeZone);
                }
                catch (Exception ex) when (ex is TimeZoneNotFoundException || ex is InvalidTimeZoneException)
                {
                    return BadRequest(Problem("displayTimeZone is not a valid time zone: " + ex.Message));
                }
            }

            List<JobSchedule> registrations = _jobSchedules
                .OrderBy(schedule => JobTypeName(schedule), StringComparer.Ordinal)
                .ToList();

            IScheduler scheduler;
            bool started;
            try
            {
                scheduler = await _schedulerFactory.GetScheduler(cancellationToken);
                started = scheduler.IsStarted;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                string message = "Quartz scheduler metadata could not be read: " + ex.Message;
                return Ok(new OperatorScheduleResponse
                {
                    GeneratedAtUtc = DateTimeOffset.UtcNow,
                    DisplayTimeZone = displayZone.Id,
                    SchedulerStarted = false,
                    SchedulerStatus = "Unavailable",
                    SchedulerMessage = message,
                    RegisteredScheduleCount = registrations.Count,
                    Items = registrations
                        .Select(registration => UnavailableItem(registration, message))
                        .ToList()
                });
            }

            List<OperatorScheduleEvidence> items = new List<OperatorScheduleEvidence>();
            foreach (JobSchedule registration in registrations)
            {
                OperatorScheduleEvidence item = CreateItem(registration);
                try
                {
                    ITrigger? trigger = await scheduler.GetTrigger(
                        new TriggerKey(item.TriggerId),
                        cancellationToken);
                    items.Add(MapTrigger(item, trigger, displayZone, started));
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    items.Add(UnavailableItem(
                        registration,
                        "Quartz trigger metadata could not be read: " + ex.Message));
                }
            }

            bool ready = started && items.All(item => item.EvidenceStatus == "Ready");
            string schedulerMessage = !started
                ? "Quartz scheduler is not started; next-fire values may be stale."
                : ready
                    ? "Quartz scheduler and mapped trigger metadata were read."
                    : "Quartz scheduler is started, but some schedule evidence is missing, unknown, or unavailable.";

            return Ok(new OperatorScheduleResponse
            {
                GeneratedAtUtc = DateTimeOffset.UtcNow,
                DisplayTimeZone = displayZone.Id,
                SchedulerStarted = started,
                SchedulerStatus = ready ? "Started" : "Degraded",
                SchedulerMessage = schedulerMessage,
                RegisteredScheduleCount = registrations.Count,
                Items = items
            });
        }

        private static OperatorScheduleEvidence CreateItem(JobSchedule registration)
        {
            string jobType = JobTypeName(registration);
            return new OperatorScheduleEvidence
            {
                JobType = jobType,
                TriggerId = registration.JobType.FullName + ".trigger",
                RegisteredCronExpression = registration.CronExpression,
                ExecutionEvidence = registration.JobType == typeof(HelloWorldJob)
                    ? "LOGGING ONLY: HelloWorldJob writes a log entry and does not create a Job ledger execution."
                    : "UNKNOWN: registration is not proof of an execution; no ledger row is joined."
            };
        }

        private static OperatorScheduleEvidence UnavailableItem(JobSchedule registration, string message)
        {
            OperatorScheduleEvidence item = CreateItem(registration);
            item.EvidenceStatus = "Unavailable";
            item.EvidenceMessage = message;
            return item;
        }

        private static OperatorScheduleEvidence MapTrigger(
            OperatorScheduleEvidence item,
            ITrigger? trigger,
            TimeZoneInfo displayZone,
            bool schedulerStarted)
        {
            if (trigger == null)
            {
                item.EvidenceStatus = "Missing";
                item.EvidenceMessage =
                    "No Quartz trigger was found for the expected identity. Registered cron text is not substituted for trigger metadata.";
                return item;
            }

            item.TriggerGroup = trigger.Key?.Group;
            DateTimeOffset? nextFire = trigger.GetNextFireTimeUtc();
            DateTimeOffset? previousFire = trigger.GetPreviousFireTimeUtc();
            item.NextFireAtUtc = nextFire?.ToUniversalTime();
            item.NextFireAtDisplay = item.NextFireAtUtc.HasValue
                ? TimeZoneInfo.ConvertTime(item.NextFireAtUtc.Value, displayZone)
                : null;
            item.PreviousFireAtUtc = previousFire?.ToUniversalTime();
            item.LastOutcomeAtUtc = null;

            if (trigger is ICronTrigger cron)
            {
                item.TriggerType = "ICronTrigger";
                item.CronExpression = cron.CronExpressionString;
                item.TriggerTimeZone = cron.TimeZone?.Id;
                item.EvidenceStatus = "Ready";
                item.EvidenceMessage = "Cron and next-fire values were read from the Quartz trigger.";
            }
            else if (trigger is ISimpleTrigger simple)
            {
                item.TriggerType = "ISimpleTrigger";
                item.RepeatInterval = simple.RepeatInterval;
                item.RepeatCount = simple.RepeatCount;
                item.EvidenceStatus = "Ready";
                item.EvidenceMessage = "Simple-trigger interval and next-fire values were read from Quartz.";
            }
            else
            {
                item.TriggerType = trigger.GetType().FullName ?? trigger.GetType().Name;
                item.EvidenceStatus = "Unknown";
                item.EvidenceMessage =
                    "The trigger type is not mapped; only common next/previous fire metadata is shown.";
            }

            if (!schedulerStarted && item.EvidenceStatus == "Ready")
            {
                item.EvidenceStatus = "Degraded";
                item.EvidenceMessage += " Scheduler is not started; next-fire values may be stale.";
            }

            return item;
        }

        /// <summary>Resolves platform timezone data, with a deterministic test seam.</summary>
        protected virtual TimeZoneInfo ResolveDisplayTimeZone(string displayTimeZone)
        {
            return TimeZoneInfo.FindSystemTimeZoneById(displayTimeZone);
        }

        private static string JobTypeName(JobSchedule schedule)
        {
            return schedule.JobType.FullName ?? schedule.JobType.Name;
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
