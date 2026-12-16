using System.Diagnostics;

namespace UniSandbox.Tests
{
    internal sealed class GitTests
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
        public void IsIgnored_IsTrueForAnIgnoredFolder()
        {
            InitRepository();
            File.WriteAllText(Path.Combine(m_root, ".gitignore"), "Sandboxes/\n");

            Assert.That(Git.IsIgnored(Directory.CreateDirectory(Path.Combine(m_root, "Sandboxes")).FullName), Is.True);
        }

        [Test]
        public void IsIgnored_IsFalseForAFolderThatIsNotIgnored()
        {
            InitRepository();

            Assert.That(Git.IsIgnored(Directory.CreateDirectory(Path.Combine(m_root, "Sandboxes")).FullName), Is.False);
        }

        [Test]
        public void IsIgnored_IsNullOutsideARepository()
        {
            Assert.That(Git.IsIgnored(Directory.CreateDirectory(Path.Combine(m_root, "Sandboxes")).FullName), Is.Null);
        }

        private void InitRepository()
        {
            ProcessStartInfo startInfo = new("git") { WorkingDirectory = m_root };
            foreach (string argument in new[] { "init", "--quiet" }) startInfo.ArgumentList.Add(argument);
            using Process process = Process.Start(startInfo)!;
            process.WaitForExit();
            Assert.That(process.ExitCode, Is.Zero);
        }
    }
}
