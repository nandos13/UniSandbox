namespace UniSandbox.Tests
{
    internal sealed class UnityMajorMinorTests
    {
        [TestCase("6000.0", 6000, 0)]
        [TestCase("2023.2", 2023, 2)]
        [TestCase("6000.10", 6000, 10)]
        public void TryParse_ReadsEachPart(string text, int major, int minor)
        {
            Assert.That(UnityMajorMinor.TryParse(text, out UnityMajorMinor majorMinor), Is.True);
            Assert.That(majorMinor, Is.EqualTo(new UnityMajorMinor(major, minor)));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("6000")]
        [TestCase("6000.")]
        [TestCase(".0")]
        [TestCase("6000.0.85")]
        [TestCase("6000.0.85f2")]
        [TestCase("6000.x")]
        [TestCase(" 6000.0")]
        [TestCase("6000.0 ")]
        [TestCase("6000.0\n")]
        [TestCase("1234567890.0")]
        public void TryParse_RejectsAnythingElse(string? text)
        {
            Assert.That(UnityMajorMinor.TryParse(text, out _), Is.False);
        }

        [TestCase("6000.0")]
        [TestCase("2023.2")]
        [TestCase("6000.10")]
        public void ToString_MatchesParsedText(string text)
        {
            Assert.That(UnityMajorMinor.TryParse(text, out UnityMajorMinor majorMinor), Is.True);
            Assert.That(majorMinor.ToString(), Is.EqualTo(text));
        }

        [Test]
        public void CompareTo_OrdersNumerically()
        {
            UnityMajorMinor[] expected =
            {
                new(2023, 2),
                new(6000, 0),
                new(6000, 9),
                new(6000, 10),
            };
            List<UnityMajorMinor> versions = expected.Reverse().ToList();

            versions.Sort();

            Assert.That(versions, Is.EqualTo(expected));
        }
    }
}
