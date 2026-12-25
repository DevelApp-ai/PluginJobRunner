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
        // Generate rooted inputs and expected values with the same platform
        // normalization as the resolver. This keeps the contract identical on
        // Linux and Windows instead of hard-coding Unix separators.
        private static readonly string Base = Path.GetFullPath("/app");
        private static readonly string EnvPlugins = Path.GetFullPath("/env-plugins");
        private static readonly string ConfigPlugins = Path.GetFullPath("/config-plugins");

        [Fact]
        public void EnvironmentVariable_TakesPrecedence_OverConfigValue()
        {
            var resolved = PluginDirectoryResolver.Resolve(
                environmentValue: EnvPlugins,
                configValue: ConfigPlugins,
                currentDirectory: Base);

            Assert.Equal(EnvPlugins, resolved);
        }

        [Fact]
        public void ConfigValue_IsUsed_WhenEnvironmentVariableIsUnset()
        {
            var resolved = PluginDirectoryResolver.Resolve(
                environmentValue: null,
                configValue: ConfigPlugins,
                currentDirectory: Base);

            Assert.Equal(ConfigPlugins, resolved);
        }

        [Fact]
        public void RelativeConfigValue_IsResolvedAbsolute_NotCrashingTheLoader()
        {
            var resolved = PluginDirectoryResolver.Resolve(
                environmentValue: null,
                configValue: "Plugins",
                currentDirectory: Base);

            Assert.Equal(UnderBase("Plugins"), resolved);
            Assert.True(Path.IsPathRooted(resolved));
        }

        [Fact]
        public void Default_IsPlugins_UnderTheCurrentDirectory()
        {
            var resolved = PluginDirectoryResolver.Resolve(
                environmentValue: null,
                configValue: null,
                currentDirectory: Base);

            Assert.Equal(UnderBase("Plugins"), resolved);
        }

        [Fact]
        public void BlankEnvironmentVariable_IsIgnored_InFavourOfConfig()
        {
            var resolved = PluginDirectoryResolver.Resolve(
                environmentValue: "  ",
                configValue: ConfigPlugins,
                currentDirectory: Base);

            Assert.Equal(ConfigPlugins, resolved);
        }

        [Fact]
        public void RelativeEnvironmentVariable_IsAlsoResolvedAbsolute()
        {
            var resolved = PluginDirectoryResolver.Resolve(
                environmentValue: "env-plugins",
                configValue: ConfigPlugins,
                currentDirectory: Base);

            Assert.Equal(UnderBase("env-plugins"), resolved);
        }

        private static string UnderBase(string folder)
        {
            return Path.GetFullPath(Path.Combine(Base, folder));
        }
    }
}
