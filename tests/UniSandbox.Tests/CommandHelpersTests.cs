namespace UniSandbox.Tests
{
    internal sealed class CommandHelpersTests
    {
        [Test]
        public void TrySelectEditors_SelectsEveryEditorWithoutLines()
        {
            List<ConfiguredEditor> editors = CreateEditors("6000.0", "6000.3", "6000.5");

            bool found = CommandHelpers.TrySelectEditors(
                editors, Array.Empty<string>(), out List<ConfiguredEditor> selected);

            Assert.That(found, Is.True);
            Assert.That(selected, Is.EqualTo(editors));
        }

        [Test]
        public void TrySelectEditors_KeepsTheConfiguredOrder()
        {
            List<ConfiguredEditor> editors = CreateEditors("6000.0", "6000.3", "6000.5");

            bool found = CommandHelpers.TrySelectEditors(
                editors, new[] { "6000.5", "6000.0", "6000.5" }, out List<ConfiguredEditor> selected);

            Assert.That(found, Is.True);
            Assert.That(selected, Is.EqualTo(new[] { editors[0], editors[2] }));
        }

        [TestCase("6000.1")]
        [TestCase("6000.0.85f2")]
        [TestCase("latest")]
        public void TrySelectEditors_FailsForALineThatIsNotConfigured(string line)
        {
            List<ConfiguredEditor> editors = CreateEditors("6000.0", "6000.5");

            Assert.That(CommandHelpers.TrySelectEditors(editors, new[] { "6000.5", line }, out _), Is.False);
        }

        private static List<ConfiguredEditor> CreateEditors(params string[] lines)
        {
            List<ConfiguredEditor> editors = new();
            foreach (string text in lines)
            {
                Assert.That(UnityVersionLine.TryParse(text, out UnityVersionLine line), Is.True);
                editors.Add(new(line, null, $"/repo/Sandboxes/{text}", editors.Count == 0));
            }

            return editors;
        }
    }
}
