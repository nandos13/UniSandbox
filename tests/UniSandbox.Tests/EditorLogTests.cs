namespace UniSandbox.Tests
{
    internal sealed class EditorLogTests
    {
        private string m_root = "";

        [SetUp]
        public void SetUp()
        {
            m_root = Directory.CreateTempSubdirectory("UniSandbox.Tests-").FullName;
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(m_root, recursive: true);
        }

        [Test]
        public void FindPackageErrors_ReturnsTheErrorReport()
        {
            string log = WriteLog("""
                [Package Manager] Done resolving packages in 0.11 seconds
                An error occurred while resolving packages:
                  Project has invalid dependencies:
                    com.example.package: The file [/tmp/x/package.json] cannot be found
                [Licensing::Client] Successfully resolved entitlement details
                """);

            Assert.That(EditorLog.FindPackageErrors(log), Is.EqualTo(new[]
            {
                "An error occurred while resolving packages:",
                "  Project has invalid dependencies:",
                "    com.example.package: The file [/tmp/x/package.json] cannot be found",
            }));
        }

        [Test]
        public void FindPackageErrors_ReturnsNothingForACleanLog()
        {
            string log = WriteLog("""
                [Package Manager] Done resolving packages in 0.11 seconds
                  Local Tarball packages:
                Exiting batchmode successfully now!
                """);

            Assert.That(EditorLog.FindPackageErrors(log), Is.Empty);
        }

        [Test]
        public void FindPackageErrors_ReturnsNothingWithoutALog()
        {
            Assert.That(EditorLog.FindPackageErrors(Path.Combine(m_root, "missing.log")), Is.Empty);
        }

        private string WriteLog(string text)
        {
            string path = Path.Combine(m_root, "Editor.log");
            File.WriteAllText(path, text);
            return path;
        }
    }
}
