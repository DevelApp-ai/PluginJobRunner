using System;
using System.IO;

namespace JobRunner
{
    /// <summary>
    /// Resolves the plugin directory (issue #21) with the documented precedence
    /// and without the startup crash on relative values:
    ///
    /// 1. JOBRUNNER_PLUGIN_DIRECTORY environment variable (the documented
    ///    container contract) — takes effect even when appsettings carries a
    ///    "PluginDirectory" value.
    /// 2. The "PluginDirectory" configuration key.
    /// 3. "Plugins" under the current directory.
    ///
    /// The result is ALWAYS absolute (relative inputs are resolved against the
    /// current directory) so the downstream `new Uri(...)` cannot throw
    /// UriFormatException.
    /// </summary>
    public static class PluginDirectoryResolver
    {
        public const string EnvironmentVariable = "JOBRUNNER_PLUGIN_DIRECTORY";
        public const string ConfigKey = "PluginDirectory";
        public const string DefaultFolderName = "Plugins";

        public static string Resolve(string? environmentValue, string? configValue, string? currentDirectory = null)
        {
            var baseDirectory = string.IsNullOrWhiteSpace(currentDirectory)
                ? Directory.GetCurrentDirectory()
                : currentDirectory;

            var value = !string.IsNullOrWhiteSpace(environmentValue)
                ? environmentValue
                : (!string.IsNullOrWhiteSpace(configValue)
                    ? configValue
                    : Path.Combine(baseDirectory, DefaultFolderName));

            return ToAbsolutePath(value!, baseDirectory);
        }

        private static string ToAbsolutePath(string value, string baseDirectory)
        {
            if (Uri.TryCreate(value, UriKind.Absolute, out var absolute)
                && absolute.IsAbsoluteUri
                && !absolute.IsFile
                && !absolute.IsUnc)
            {
                // Already a non-file URI (e.g. file plugin loader contract);
                // return as-is.
                return value;
            }

            return Path.IsPathRooted(value)
                ? Path.GetFullPath(value)
                : Path.GetFullPath(Path.Combine(baseDirectory, value));
        }
    }
}
