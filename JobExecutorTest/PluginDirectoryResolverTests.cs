using JobRunner;
using System.IO;
using Xunit;

namespace JobExecutorTest
{
    /// <summary>
    /// Contract tests for the plugin directory resolution (issue #21):
    /// documented precedence (env var wins over config) and no startup crash
    /// on relative values (always resolved to an absolute path).
    /// </summary>
    public class PluginDirectoryResolverTests
    {
        private const string Base = "/app";

        [Fact]
        public void EnvironmentVariable_TakesPrecedence_OverConfigValue()
        {
            var resolved = PluginDirectoryResolver.Resolve(
                environmentValue: "/env-plugins",
                configValue: "/config-plugins",
                currentDirectory: Base);

            Assert.Equal("/env-plugins", resolved);
        }

        [Fact]
        public void ConfigValue_IsUsed_WhenEnvironmentVariableIsUnset()
        {
            var resolved = PluginDirectoryResolver.Resolve(
                environmentValue: null,
                configValue: "/config-plugins",
                currentDirectory: Base);

            Assert.Equal("/config-plugins", resolved);
        }

        [Fact]
        public void RelativeConfigValue_IsResolvedAbsolute_NotCrashingTheLoader()
        {
            var resolved = PluginDirectoryResolver.Resolve(
                environmentValue: null,
                configValue: "Plugins",
                currentDirectory: "/app");

            Assert.Equal("/app/Plugins", resolved);
            Assert.True(Path.IsPathRooted(resolved));
        }

        [Fact]
        public void Default_IsPlugins_UnderTheCurrentDirectory()
        {
            var resolved = PluginDirectoryResolver.Resolve(
                environmentValue: null,
                configValue: null,
                currentDirectory: "/app");

            Assert.Equal("/app/Plugins", resolved);
        }

        [Fact]
        public void BlankEnvironmentVariable_IsIgnored_InFavourOfConfig()
        {
            var resolved = PluginDirectoryResolver.Resolve(
                environmentValue: "  ",
                configValue: "/config-plugins",
                currentDirectory: Base);

            Assert.Equal("/config-plugins", resolved);
        }

        [Fact]
        public void RelativeEnvironmentVariable_IsAlsoResolvedAbsolute()
        {
            var resolved = PluginDirectoryResolver.Resolve(
                environmentValue: "env-plugins",
                configValue: "/config-plugins",
                currentDirectory: "/app");

            Assert.Equal("/app/env-plugins", resolved);
        }
    }
}
