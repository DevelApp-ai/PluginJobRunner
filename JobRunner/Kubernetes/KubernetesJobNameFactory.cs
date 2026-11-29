using System;
using System.Globalization;

namespace JobRunner.Kubernetes
{
    /// <summary>
    /// Deterministic batch/v1 Job names for PJR-issued workloads (PJR #19).
    ///
    /// Idempotency after a workload move: the name is derived only from the
    /// workload id, the trigger identity and the scheduled fire time, so a
    /// re-scheduled fire on a new cluster (or a duplicate fire after a restart)
    /// computes the SAME name; the create call then conflicts (409) and the
    /// dispatcher treats it as already-fired instead of double-firing.
    /// </summary>
    public static class KubernetesJobNameFactory
    {
        /// <summary>
        /// RFC 1123 label rules: lowercase alphanumeric or '-', start/end
        /// alphanumeric, max 63 characters.
        /// </summary>
        public static string Create(string workloadId, string triggerId, DateTimeOffset scheduledFireTimeUtc)
        {
            var workload = Sanitize(workloadId, "pjr");
            var trigger = Sanitize(triggerId, "trigger");
            var fire = scheduledFireTimeUtc.UtcDateTime.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);

            // Fire timestamp is fixed width (14) and the most valuable part for
            // uniqueness; truncate the human-readable prefix to keep <= 63 chars.
            var prefix = $"{workload}-{trigger}-";
            const int maxNameLength = 63;
            var maxPrefixLength = maxNameLength - fire.Length;
            if (prefix.Length > maxPrefixLength)
            {
                // Keep the trailing separator; TrimEnd first so the final name
                // never exceeds 63 characters.
                prefix = prefix.Substring(0, maxPrefixLength - 1).TrimEnd('-') + "-";
            }

            return $"{prefix}{fire}";
        }

        private static string Sanitize(string value, string fallback)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                value = fallback;
            }

            var chars = value.ToLowerInvariant().ToCharArray();
            for (var i = 0; i < chars.Length; i++)
            {
                var c = chars[i];
                if (char.IsLetterOrDigit(c) && c < 128)
                {
                    continue;
                }
                chars[i] = '-';
            }

            var sanitized = new string(chars).Trim('-');
            return sanitized.Length == 0 ? fallback : sanitized;
        }
    }
}
