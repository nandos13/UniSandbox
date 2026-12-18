namespace UniSandbox.Tests
{
    internal sealed class UnityVersionTests
    {
        [TestCase("2023.2.22f1", 2023, 2, 22, UnityReleaseType.Final, 1)]
        [TestCase("6000.0.85f2", 6000, 0, 85, UnityReleaseType.Final, 2)]
        [TestCase("6000.1.0a12", 6000, 1, 0, UnityReleaseType.Alpha, 12)]
        [TestCase("6000.1.0b3", 6000, 1, 0, UnityReleaseType.Beta, 3)]
        [TestCase("2019.4.1p1", 2019, 4, 1, UnityReleaseType.Patch, 1)]
        public void TryParse_ReadsEachPart(
            string text, int major, int minor, int patch, UnityReleaseType releaseType, int revision)
        {
            Assert.That(UnityVersion.TryParse(text, out UnityVersion version), Is.True);
            Assert.That(version, Is.EqualTo(new UnityVersion(major, minor, patch, releaseType, revision)));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("6000.0")]
        [TestCase("6000.0.85")]
        [TestCase("6000.0.85f")]
        [TestCase("6000.0.f2")]
        [TestCase("6000.0.85x2")]
        [TestCase("6000.0.85F2")]
        [TestCase("6000.0.85f2c1")]
        [TestCase(" 6000.0.85f2")]
        [TestCase("6000.0.85f2 ")]
        [TestCase("6000.0.85f2\n")]
        [TestCase("\u0666000.0.85f2")]
        [TestCase("1234567890.0.0f1")]
        [TestCase("Downloads")]
        public void TryParse_RejectsAnythingElse(string? text)
        {
            Assert.That(UnityVersion.TryParse(text, out _), Is.False);
        }

        [TestCase("2023.2.22f1")]
        [TestCase("6000.0.85f2")]
        [TestCase("6000.1.0a12")]
        [TestCase("6000.1.0b3")]
        [TestCase("2019.4.1p1")]
        public void ToString_MatchesParsedText(string text)
        {
            Assert.That(Parse(text).ToString(), Is.EqualTo(text));
        }

        [Test]
        public void CompareTo_OrdersNumericallyThenByReleaseType()
        {
            string[] expected =
            {
                "2023.2.22f1",
                "6000.0.85f2",
                "6000.0.85f10",
                "6000.1.0a12",
                "6000.1.0b3",
                "6000.1.0f1",
                "6000.1.0p1",
                "6000.5.6f1",
                "6000.9.0f1",
                "6000.10.0f1",
            };
            List<UnityVersion> versions = expected.Reverse().Select(Parse).ToList();

            versions.Sort();

            Assert.That(versions.Select(version => version.ToString()), Is.EqualTo(expected));
        }

        [Test]
        public void MajorMinor_IsTheMajorAndMinorVersion()
        {
            Assert.That(Parse("6000.0.85f2").MajorMinor, Is.EqualTo(new UnityMajorMinor(6000, 0)));
        }

        private static UnityVersion Parse(string text)
        {
            Assert.That(UnityVersion.TryParse(text, out UnityVersion version), Is.True, text);
            return version;
        }
    }
}
