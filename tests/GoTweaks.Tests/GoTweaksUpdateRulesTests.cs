using XboxGamingBarHelper.Services;
using Xunit;

namespace GoTweaks.Tests
{
    public class GoTweaksUpdateRulesTests
    {
        [Theory]
        [InlineData("https://github.com/org/repo/release.zip", true)]
        [InlineData("https://API.GitHub.com/", true)]
        [InlineData("https://githubusercontent.com/", true)]
        [InlineData("https://release-assets.githubusercontent.com/a?token=123", true)]
        [InlineData("https://evilgithub.com/", false)]
        [InlineData("https://evilgithubusercontent.com/", false)]
        [InlineData("https://github.com.example.org/", false)]
        [InlineData("https://github.com@example.org/", false)]
        [InlineData("http://github.com/", false)]
        [InlineData("file:///tmp/test.zip", false)]
        [InlineData("invalid", false)]
        [InlineData(null, false)]
        public void ChecksSchemeAndHost(string url, bool allowed)
        {
            Assert.Equal(allowed, GoTweaksUpdateRules.IsAllowedDownloadUrl(url));
        }

        [Theory]
        [InlineData(" v1.10 ", "1.9.9", true)]
        [InlineData("V1.2.3.1", "1.2.3", true)]
        [InlineData("1.2", "1.2.0.0", false)]
        [InlineData("1.2.0.0", "1.2", false)]
        [InlineData("1.2.3-beta", "1.2.3", false)]
        [InlineData("1.9", "1.10", false)]
        [InlineData("preview", "PREVIEW", false)]
        [InlineData(null, "1.0", false)]
        [InlineData("1.0", "", false)]
        public void ComparesReleaseTagToInstalledVersion(string tag, string current, bool newer)
        {
            var candidate = GoTweaksUpdateRules.NormaliseVersion(tag);
            Assert.Equal(newer, GoTweaksUpdateRules.IsNewer(candidate, current));
        }

        // Releases are X.Y.Z.0 with tag vX.Y.Z; test builds count up in the last number.
        [Theory]
        [InlineData("v16.0.0", "0.3.2556.0", true)]
        [InlineData("v16.0.0", "0.3.2839.0", true)]
        [InlineData("v16.0.0", "16.0.0.0", false)]
        [InlineData("v16.0.0", "16.0.0.3", false)]
        [InlineData("v16.0.1", "16.0.0.3", true)]
        [InlineData("v0.3.2556", "16.0.0.0", false)]
        public void ReleaseTagsOrderAcrossTheRenumbering(string tag, string installed, bool newer)
        {
            Assert.Equal(newer, GoTweaksUpdateRules.IsNewer(GoTweaksUpdateRules.NormaliseVersion(tag), installed));
        }
    }
}
