using System.Text.Json.Nodes;

namespace UniSandbox.Tests
{
    internal sealed class SandboxManifestTests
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

        [TestCase("/repo/Sandboxes/6000.0", "/repo/UnityPackage", "file:../../../UnityPackage")]
        [TestCase("/repo/Sandboxes/6000.0", "/repo/Packages/Harness", "file:../../../Packages/Harness")]
        [TestCase("/repo/Build/Sandboxes/6000.0", "/repo/UnityPackage", "file:../../../../UnityPackage")]
        public void GetLiveReference_IsRelativeToThePackagesFolder(string sandbox, string package, string expected)
        {
            Assert.That(SandboxManifest.GetLiveReference(sandbox, package), Is.EqualTo(expected));
        }

        [TestCase("""{ "dependencies": { "com.example.package": "file:../../../UnityPackage" } }""", true)]
        [TestCase("""{ "dependencies": { "com.example.package": "file:../Snapshots/com.example.package.tgz" } }""", false)]
        [TestCase("""{ "dependencies": { "com.unity.modules.ai": "1.0.0" } }""", false)]
        [TestCase("{}", false)]
        [TestCase("[]", false)]
        [TestCase("{", false)]
        public void UsesLiveFolders_IsTrueForAFileEntryThatIsNotATarball(string json, bool expected)
        {
            Assert.That(SandboxManifest.UsesLiveFolders(WriteManifest(json)), Is.EqualTo(expected));
        }

        [Test]
        public void UsesLiveFolders_IsFalseWithoutAManifest()
        {
            Assert.That(SandboxManifest.UsesLiveFolders(Path.Combine(m_root, "manifest.json")), Is.False);
        }

        [Test]
        public void SetDependencies_AddsAndReplacesEntriesAndKeepsTheRest()
        {
            string path = WriteManifest("""
                {
                  "dependencies": {
                    "com.unity.modules.ai": "1.0.0",
                    "com.unity.ide.rider": "1.0.0"
                  },
                  "testables": ["com.example.package"]
                }
                """);

            SandboxManifest.SetDependencies(path, new[]
            {
                ("com.example.package", "file:../../../UnityPackage"),
                ("com.unity.ide.rider", "3.0.39"),
            },
            testables: new[] { "com.example.package" });

            JsonNode manifest = JsonNode.Parse(File.ReadAllText(path))!;
            Assert.That(manifest["dependencies"]!.ToJsonString(), Is.EqualTo(
                """{"com.unity.modules.ai":"1.0.0","com.unity.ide.rider":"3.0.39","com.example.package":"file:../../../UnityPackage"}"""));
            Assert.That(manifest["testables"]!.ToJsonString(), Is.EqualTo("""["com.example.package"]"""));
        }

        [Test]
        public void SetDependencies_RemovesOtherFileEntries()
        {
            string path = WriteManifest("""
                {
                  "dependencies": {
                    "com.unity.modules.ai": "1.0.0",
                    "com.example.removed": "file:../../../Removed",
                    "com.example.package": "file:../../../UnityPackage"
                  }
                }
                """);

            SandboxManifest.SetDependencies(
                path,
                new[] { ("com.example.package", "file:../Snapshots/com.example.package.tgz") },
                testables: new[] { "com.example.package" });

            Assert.That(JsonNode.Parse(File.ReadAllText(path))!["dependencies"]!.ToJsonString(), Is.EqualTo(
                """{"com.unity.modules.ai":"1.0.0","com.example.package":"file:../Snapshots/com.example.package.tgz"}"""));
        }

        [Test]
        public void SetDependencies_AddsAMissingDependenciesObject()
        {
            string path = WriteManifest("{}");

            SandboxManifest.SetDependencies(
                path, new[] { ("com.example.package", "file:../Package") }, testables: new[] { "com.example.package" });

            Assert.That(JsonNode.Parse(File.ReadAllText(path))!["dependencies"]!.ToJsonString(), Is.EqualTo(
                """{"com.example.package":"file:../Package"}"""));
        }

        [Test]
        public void SetDependencies_AddsTestablesAndKeepsTheOthers()
        {
            string path = WriteManifest("""{ "testables": ["com.unity.other", "com.example.harness"] }""");

            SandboxManifest.SetDependencies(
                path, Array.Empty<(string, string)>(), testables: new[] { "com.example.package", "com.example.harness" });

            Assert.That(JsonNode.Parse(File.ReadAllText(path))!["testables"]!.ToJsonString(), Is.EqualTo(
                """["com.unity.other","com.example.harness","com.example.package"]"""));
        }

        [Test]
        public void SetDependencies_RemovesTheTestableOfARemovedFileEntry()
        {
            string path = WriteManifest("""
                {
                  "dependencies": { "com.example.removed": "file:../../../Removed" },
                  "testables": ["com.example.removed", "com.unity.other"]
                }
                """);

            SandboxManifest.SetDependencies(
                path, new[] { ("com.example.package", "file:../Package") }, testables: new[] { "com.example.package" });

            Assert.That(JsonNode.Parse(File.ReadAllText(path))!["testables"]!.ToJsonString(), Is.EqualTo(
                """["com.unity.other","com.example.package"]"""));
        }

        [Test]
        public void SetDependencies_LeavesOutAnEmptyTestablesList()
        {
            string path = WriteManifest("""{ "testables": [] }""");

            SandboxManifest.SetDependencies(path, Array.Empty<(string, string)>(), testables: Array.Empty<string>());

            Assert.That(JsonNode.Parse(File.ReadAllText(path))!["testables"], Is.Null);
        }

        private string WriteManifest(string json)
        {
            string path = Path.Combine(m_root, "manifest.json");
            File.WriteAllText(path, json);
            return path;
        }
    }
}
