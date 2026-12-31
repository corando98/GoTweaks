using System;
using System.IO;
using XboxGamingBarHelper.Core;
using XboxGamingBarHelper.Settings;
using Xunit;

namespace GoTweaks.Tests
{
    public class DriverInstallTests : IDisposable
    {
        // SHA-256 of "abc"
        private const string Sha = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
        private readonly string path = Path.GetTempFileName();

        public DriverInstallTests() => File.WriteAllText(path, "abc");
        public void Dispose() => File.Delete(path);

        [Fact]
        public void MatchingFileIsOpenedAndCanBeReadWhileHeld()
        {
            using (VerifiedDownload.OpenVerified(path, Sha.ToUpperInvariant()))
            using (var second = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                Assert.Equal(3, second.Length);
        }

        [Fact]
        public void ChangedFileIsRejectedAndReleased()
        {
            File.WriteAllText(path, "abd");
            Assert.Throws<InvalidDataException>(() => VerifiedDownload.OpenVerified(path, Sha));
            File.WriteAllText(path, "abc");
            VerifiedDownload.OpenVerified(path, Sha).Dispose();
        }

        [Theory]
        [InlineData("0.9.7.5", true)]
        [InlineData("0.9.7.7", false)]
        [InlineData("0.9.7.8", true)]
        [InlineData("0.9.8.0", false)]
        [InlineData("0.9.8.1", false)]
        public void OnlyVersionsWithDocumentedCrashesAreFlagged(string version, bool flagged) =>
            Assert.Equal(flagged, UsbipVersions.CanCrashWindows(Version.Parse(version)));

        [Fact]
        public void UnknownVersionIsNotFlagged() => Assert.False(UsbipVersions.CanCrashWindows(null));

        [Fact]
        public void RecommendedVersionIsNotFlagged() => Assert.False(UsbipVersions.CanCrashWindows(UsbipVersions.Recommended));
    }
}
