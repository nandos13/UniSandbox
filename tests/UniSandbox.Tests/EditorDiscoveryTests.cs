using System.Runtime.Versioning;

namespace UniSandbox.Tests
{
    [SupportedOSPlatform("linux")]
    internal sealed class EditorDiscoveryTests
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
        public void FindInstalls_ReturnsCompleteInstallsInVersionOrder()
        {
            string root = Path.Combine(m_root, "Editor");
            string newer = CreateInstall(root, "6000.5.6f1");
            string older = CreateInstall(root, "2023.2.22f1");
            Directory.CreateDirectory(Path.Combine(root, "6000.0.85f2", "Editor"));
            Directory.CreateDirectory(Path.Combine(root, "Downloads"));
            File.WriteAllText(Path.Combine(root, "6000.1.0f1"), "");

            List<EditorInstall> installs = EditorDiscovery.FindInstalls(new[] { root });

            Assert.That(installs, Is.EqualTo(new[]
            {
                Expected(Version("2023.2.22f1"), older),
                Expected(Version("6000.5.6f1"), newer),
            }));

            static EditorInstall Expected(UnityVersion version, string folder) => new(
                version,
                folder,
                Path.Combine(folder, "Editor", "Unity"),
                Path.Combine(folder, "Editor", "Data"));
        }

        [Test]
        public void FindInstalls_SkipsMissingRoots()
        {
            string root = Path.Combine(m_root, "Editor");
            CreateInstall(root, "6000.0.85f2");

            List<EditorInstall> installs = EditorDiscovery.FindInstalls(
                new[] { Path.Combine(m_root, "Missing"), root });

            Assert.That(installs.Select(install => install.Version), Is.EqualTo(new[] { Version("6000.0.85f2") }));
        }

        [Test]
        public void FindInstalls_TakesADuplicateVersionFromTheFirstRoot()
        {
            string first = CreateInstall(Path.Combine(m_root, "First"), "6000.0.85f2");
            CreateInstall(Path.Combine(m_root, "Second"), "6000.0.85f2");

            List<EditorInstall> installs = EditorDiscovery.FindInstalls(
                new[] { Path.Combine(m_root, "First"), Path.Combine(m_root, "Second") });

            Assert.That(installs.Select(install => install.Folder), Is.EqualTo(new[] { first }));
        }

        private static string CreateInstall(string root, string version)
        {
            string folder = Path.Combine(root, version);
            Directory.CreateDirectory(Path.Combine(folder, "Editor"));
            File.WriteAllText(Path.Combine(folder, "Editor", "Unity"), "");
            return folder;
        }

        private static UnityVersion Version(string text)
        {
            Assert.That(UnityVersion.TryParse(text, out UnityVersion version), Is.True, text);
            return version;
        }
    }
}
