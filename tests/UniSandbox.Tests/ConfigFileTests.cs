using System.Text.Json;

namespace UniSandbox.Tests
{
    internal sealed class ConfigFileTests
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
        public void Load_ReadsEveryKey()
        {
            string path = WriteConfig(m_root, """
                {
                  // A comment.
                  "sandboxDir": "Build/Sandboxes",
                  "editors": ["6000.0", "6000.5.6f1",],
                  "packages": ["UnityPackage"],
                  "runTests": false,
                }
                """);

            ConfigFile config = ConfigFile.Load(path);

            Assert.That(config.SandboxDir, Is.EqualTo("Build/Sandboxes"));
            Assert.That(config.Editors, Is.EqualTo(new[] { "6000.0", "6000.5.6f1" }));
            Assert.That(config.Packages, Is.EqualTo(new[] { "UnityPackage" }));
            Assert.That(config.RunTests, Is.False);
        }

        [TestCase("""{ "editors": [], "packages": [] }""")]
        [TestCase("""{ "editors": [], "packages": [], "sandboxDir": null }""")]
        public void Load_LeavesAnOmittedSandboxDirNull(string json)
        {
            string path = WriteConfig(m_root, json);

            Assert.That(ConfigFile.Load(path).SandboxDir, Is.Null);
        }

        [TestCase("""{ "editors": [], "packages": [] }""")]
        [TestCase("""{ "editors": [], "packages": [], "runTests": null }""")]
        public void Load_LeavesAnOmittedRunTestsNull(string json)
        {
            string path = WriteConfig(m_root, json);

            Assert.That(ConfigFile.Load(path).RunTests, Is.Null);
        }

        [TestCase("")]
        [TestCase("null")]
        [TestCase("[]")]
        [TestCase("""{ "editors": [], "packages": [] """)]
        [TestCase("""{ "packages": [] }""")]
        [TestCase("""{ "editors": [] }""")]
        [TestCase("""{ "editors": null, "packages": [] }""")]
        [TestCase("""{ "editors": "6000.0", "packages": [] }""")]
        [TestCase("""{ "editors": [], "packages": [], "editor": [] }""")]
        [TestCase("""{ "Editors": [], "packages": [] }""")]
        public void Load_RejectsAnythingElse(string json)
        {
            string path = WriteConfig(m_root, json);

            Assert.That(() => ConfigFile.Load(path), Throws.InstanceOf<JsonException>());
        }

        [TestCase("null", "The config must be a JSON object.")]
        [TestCase("[]", "The config must be a JSON object.")]
        [TestCase("""{ "packages": [] }""", "\"editors\" is missing.")]
        [TestCase("{}", "\"editors\" and \"packages\" are missing.")]
        [TestCase("""{ "editors": null, "packages": [] }""", "\"editors\" can't be null.")]
        [TestCase("""{ "editors": [], "packages": null }""", "\"packages\" can't be null.")]
        [TestCase("""{ "editors": "6000.0", "packages": [] }""", "\"editors\" must be a list of strings.")]
        [TestCase("""{ "editors": [6000.0], "packages": [] }""", "\"editors\" must be a list of strings.")]
        [TestCase("""{ "editors": [], "packages": {} }""", "\"packages\" must be a list of strings.")]
        [TestCase("""{ "editors": [], "packages": [], "sandboxDir": 5 }""", "\"sandboxDir\" must be a string.")]
        [TestCase("""{ "editors": [], "packages": [], "runTests": "yes" }""", "\"runTests\" must be true or false.")]
        [TestCase("""{ "editors": [], "packages": [], "runTests": 1 }""", "\"runTests\" must be true or false.")]
        [TestCase("""{ "editors": [], "packages": [], "editor": [] }""", "Unknown key \"editor\".")]
        [TestCase("""{ "Editors": [], "packages": [] }""", "Unknown key \"Editors\".")]
        public void Load_DescribesTheProblem(string json, string expected)
        {
            string path = WriteConfig(m_root, json);

            Assert.That(() => ConfigFile.Load(path), Throws.InstanceOf<JsonException>().With.Message.EqualTo(expected));
        }

        [TestCase("""{ "editors": [] "packages": [] }""")]
        [TestCase("""{ "editors": [], "packages": [] } x""")]
        [TestCase("""{ "editors": [], "packages": [] """)]
        public void Load_LeavesTheLocationOutOfTheMessage(string json)
        {
            string path = WriteConfig(m_root, json);

            Assert.That(
                () => ConfigFile.Load(path),
                Throws.InstanceOf<JsonException>().With.Message.Not.Contain("LineNumber"));
        }

        [Test]
        public void Load_KeepsTheLocation()
        {
            string path = WriteConfig(m_root, "{ \"editors\": [], \"packages\": [],\n  \"editor\": [] }");

            JsonException exception = Assert.Throws<JsonException>(() => ConfigFile.Load(path));

            Assert.That(exception.LineNumber, Is.EqualTo(1));
            Assert.That(exception.BytePositionInLine, Is.EqualTo(11));
        }

        [Test]
        public void Find_SearchesParentFolders()
        {
            string path = WriteConfig(m_root, "{}");
            string start = Directory.CreateDirectory(Path.Combine(m_root, "a", "b")).FullName;

            Assert.That(ConfigFile.Find(start), Is.EqualTo(path));
        }

        [Test]
        public void Find_TakesTheNearestFile()
        {
            WriteConfig(m_root, "{}");
            string nearest = WriteConfig(Path.Combine(m_root, "a"), "{}");
            string start = Directory.CreateDirectory(Path.Combine(m_root, "a", "b")).FullName;

            Assert.That(ConfigFile.Find(start), Is.EqualTo(nearest));
        }

        [Test]
        public void Find_ReturnsNullWithoutAFile()
        {
            Assert.That(ConfigFile.Find(m_root), Is.Null);
        }

        private static string WriteConfig(string folder, string json)
        {
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, ConfigFile.FileName);
            File.WriteAllText(path, json);
            return path;
        }
    }
}
