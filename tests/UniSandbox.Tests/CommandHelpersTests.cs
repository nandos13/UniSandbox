namespace UniSandbox.Tests
{
    internal sealed class CommandHelpersTests
    {
        [Test]
        public void TrySelectEditors_SelectsEveryEditorWithoutVersions()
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
        public void TrySelectEditors_FailsForAVersionThatIsNotConfigured(string version)
        {
            List<ConfiguredEditor> editors = CreateEditors("6000.0", "6000.5");

            Assert.That(CommandHelpers.TrySelectEditors(editors, new[] { "6000.5", version }, out _), Is.False);
        }

        private static List<ConfiguredEditor> CreateEditors(params string[] versions)
        {
            List<ConfiguredEditor> editors = new();
            foreach (string text in versions)
            {
                Assert.That(UnityMajorMinor.TryParse(text, out UnityMajorMinor majorMinor), Is.True);
                editors.Add(new(majorMinor, null, $"/repo/Sandboxes/{text}", editors.Count == 0));
            }

            return editors;
        }
    }
}
