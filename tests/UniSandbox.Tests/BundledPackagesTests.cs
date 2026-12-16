namespace UniSandbox.Tests
{
    internal sealed class BundledPackagesTests
    {
        private string m_data = "";

        [SetUp]
        public void SetUp()
        {
            m_data = Directory.CreateTempSubdirectory("UniSandbox.Tests-").FullName;
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(m_data, recursive: true);
        }

        [Test]
        public void FindVersion_ReadsTheBundledVersion()
        {
            WriteManifest("""
                {
                  "schemaVersion": 4,
                  "packages": {
                    "com.unity.ide.rider": { "minimumVersion": "3.0.39", "mustBeBundled": true, "version": "3.0.39" },
                    "com.unity.sentis": { "minimumVersion": "2.2.0" }
                  }
                }
                """);

            Assert.That(BundledPackages.FindVersion(m_data, "com.unity.ide.rider"), Is.EqualTo("3.0.39"));
        }

        [TestCase("com.unity.sentis")]
        [TestCase("com.unity.ide.visualstudio")]
        public void FindVersion_ReturnsNullForAPackageWithoutAVersion(string packageName)
        {
            WriteManifest("""{ "packages": { "com.unity.sentis": { "minimumVersion": "2.2.0" } } }""");

            Assert.That(BundledPackages.FindVersion(m_data, packageName), Is.Null);
        }

        [Test]
        public void FindVersion_ReturnsNullWithoutAManifest()
        {
            Assert.That(BundledPackages.FindVersion(m_data, "com.unity.ide.rider"), Is.Null);
        }

        private void WriteManifest(string json)
        {
            string folder = Path.Combine(m_data, "Resources", "PackageManager", "Editor");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "manifest.json"), json);
        }
    }
}
