namespace UniSandbox.Tests
{
    internal sealed class SandboxLockTests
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
        public void IsOpen_IsFalseWithoutALockfile()
        {
            Assert.That(SandboxLock.IsOpen(m_root), Is.False);
        }

        [Test]
        public void IsOpen_IsFalseForALockfileLeftBehind()
        {
            CreateLockfile();

            Assert.That(SandboxLock.IsOpen(m_root), Is.False);
        }

        [Test]
        public void IsOpen_IsTrueWhileTheLockfileIsLocked()
        {
            using FileStream locked = new(CreateLockfile(), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

            Assert.That(SandboxLock.IsOpen(m_root), Is.True);
        }

        private string CreateLockfile()
        {
            string path = Path.Combine(Directory.CreateDirectory(Path.Combine(m_root, "Temp")).FullName, "UnityLockfile");
            File.WriteAllBytes(path, Array.Empty<byte>());
            return path;
        }
    }
}
