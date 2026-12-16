using System.Formats.Tar;
using System.IO.Compression;

namespace UniSandbox.Tests
{
    internal sealed class PackageSnapshotTests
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
        public void GetReference_ResolvesToGetPathFromThePackagesFolder()
        {
            string sandbox = Path.Combine(m_root, "Sandboxes", "6000.5");
            string reference = PackageSnapshot.GetReference("com.example.package");

            Assert.That(reference, Does.StartWith("file:"));
            Assert.That(
                Path.GetFullPath(Path.Combine(sandbox, "Packages", reference["file:".Length..])),
                Is.EqualTo(PackageSnapshot.GetPath(sandbox, "com.example.package")));
        }

        [Test]
        public void FindFiles_SkipsDotEntriesAndTheExcludedFolder()
        {
            foreach (string file in new[]
            {
                "package.json", "Runtime/A.cs", "Runtime/A.cs.meta", "Samples~/Sample.cs", ".gitignore",
                ".git/config", "Runtime/.hidden/B.cs", "Sandboxes~/6000.0/Packages/manifest.json",
            })
                WriteFile(file, "");

            List<string> files = PackageSnapshot.FindFiles(m_root, Path.Combine(m_root, "Sandboxes~"));

            Assert.That(files, Is.EqualTo(new[]
            {
                "Runtime/A.cs", "Runtime/A.cs.meta", "Samples~/Sample.cs", "package.json",
            }));
        }

        [Test]
        public void FindAssetsWithoutMeta_ListsFilesAndFoldersWithoutAMeta()
        {
            string[] files =
            {
                "Editor/Tool.cs", "Runtime/A.cs", "Runtime/B.cs", "Runtime/B.cs.meta", "Runtime.meta", "package.json",
                "package.json.meta",
            };

            Assert.That(PackageSnapshot.FindAssetsWithoutMeta(files), Is.EqualTo(new[]
            {
                "Editor", "Editor/Tool.cs", "Runtime/A.cs",
            }));
        }

        [TestCase("Samples~/Sample.cs")]
        [TestCase("Documentation~/Images/a.png")]
        [TestCase("Notes.tmp")]
        [TestCase("CVS/Entries")]
        [TestCase(".npmignore")]
        public void FindAssetsWithoutMeta_SkipsWhatTheEditorIgnores(string file)
        {
            Assert.That(PackageSnapshot.FindAssetsWithoutMeta(new[] { file }), Is.Empty);
        }

        [Test]
        public void Write_PutsEachFileUnderAPackageFolder()
        {
            WriteFile("package.json", "{}");
            WriteFile("Runtime/A.cs", "class A {}");
            string snapshot = Path.Combine(m_root, "Out", "snapshot.tgz");

            bool written = PackageSnapshot.Write(m_root, new[] { "Runtime/A.cs", "package.json" }, snapshot);

            Assert.That(written, Is.True);
            Assert.That(ReadEntries(snapshot), Is.EqualTo(new Dictionary<string, string>
            {
                ["package/Runtime/A.cs"] = "class A {}",
                ["package/package.json"] = "{}",
            }));
        }

        [Test]
        public void Write_KeepsANameTooLongForUstar()
        {
            string file = string.Join('/', Enumerable.Repeat(new string('a', 100), 3)) + "/A.cs";
            WriteFile(file, "class A {}");
            string snapshot = Path.Combine(m_root, "snapshot.tgz");

            PackageSnapshot.Write(m_root, new[] { file }, snapshot);

            Assert.That(ReadEntries(snapshot).Keys, Is.EqualTo(new[] { "package/" + file }));
        }

        [Test]
        public void Write_LeavesAnUnchangedSnapshotAlone()
        {
            WriteFile("package.json", "{}");
            string snapshot = Path.Combine(m_root, "snapshot.tgz");
            PackageSnapshot.Write(m_root, new[] { "package.json" }, snapshot);
            DateTime written = new(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(snapshot, written);
            File.SetLastWriteTimeUtc(Path.Combine(m_root, "package.json"), DateTime.UtcNow);

            bool rewritten = PackageSnapshot.Write(m_root, new[] { "package.json" }, snapshot);

            Assert.That(rewritten, Is.False);
            Assert.That(File.GetLastWriteTimeUtc(snapshot), Is.EqualTo(written));
            Assert.That(Directory.GetFiles(m_root, "*.new"), Is.Empty);
        }

        [Test]
        public void Write_ReplacesAChangedSnapshot()
        {
            WriteFile("package.json", "{}");
            string snapshot = Path.Combine(m_root, "snapshot.tgz");
            PackageSnapshot.Write(m_root, new[] { "package.json" }, snapshot);
            WriteFile("package.json", """{ "name": "com.example.package" }""");

            bool rewritten = PackageSnapshot.Write(m_root, new[] { "package.json" }, snapshot);

            Assert.That(rewritten, Is.True);
            Assert.That(ReadEntries(snapshot)["package/package.json"], Is.EqualTo("""{ "name": "com.example.package" }"""));
        }

        [Test]
        public void DeleteOthers_DeletesEverySnapshotButTheGivenPackages()
        {
            string sandbox = Path.Combine(m_root, "Sandbox");
            string kept = PackageSnapshot.GetPath(sandbox, "com.example.package");
            string removed = PackageSnapshot.GetPath(sandbox, "com.example.removed");
            foreach (string path in new[] { kept, removed, kept + ".new" }) WriteFile(path, "");

            List<string> deleted = PackageSnapshot.DeleteOthers(sandbox, new[] { "com.example.package" });

            Assert.That(deleted, Is.EqualTo(new[] { kept + ".new", removed }));
            Assert.That(Directory.GetFiles(Path.GetDirectoryName(kept)!), Is.EqualTo(new[] { kept }));
        }

        [Test]
        public void DeleteOthers_DoesNothingWithoutSnapshots()
        {
            Assert.That(PackageSnapshot.DeleteOthers(m_root, new[] { "com.example.package" }), Is.Empty);
        }

        [TestCase("Library/PackageCache/com.example.package@3b0f37b0c1cf/Runtime/Greeting.cs")]
        [TestCase("/repo/Sandboxes/6000.5/Library/PackageCache/com.example.package@3b0f37b0c1cf/Runtime/Greeting.cs")]
        public void GetSourcePath_MapsAPackageCachePathToThePackageFolder(string path)
        {
            Assert.That(
                PackageSnapshot.GetSourcePath("/repo/Sandboxes/6000.5", Packages, path),
                Is.EqualTo("/repo/UnityPackage/Runtime/Greeting.cs"));
        }

        [TestCase("Assets/Probe.cs", "/repo/Sandboxes/6000.5/Assets/Probe.cs")]
        [TestCase("/repo/UnityPackage/Runtime/Greeting.cs", "/repo/UnityPackage/Runtime/Greeting.cs")]
        [TestCase(
            "Library/PackageCache/com.unity.ide.rider@a1b2c3d4e5f6/Rider/Editor/Util.cs",
            "/repo/Sandboxes/6000.5/Library/PackageCache/com.unity.ide.rider@a1b2c3d4e5f6/Rider/Editor/Util.cs")]
        public void GetSourcePath_GivesAnyOtherPathInFull(string path, string expected)
        {
            Assert.That(PackageSnapshot.GetSourcePath("/repo/Sandboxes/6000.5", Packages, path), Is.EqualTo(expected));
        }

        private static ConfiguredPackage[] Packages => new[]
        {
            new ConfiguredPackage("/repo/UnityPackage", "com.example.package"),
            new ConfiguredPackage("/repo/TestHarness", "com.example.harness"),
        };

        private void WriteFile(string relativePath, string contents)
        {
            string path = Path.Combine(m_root, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, contents);
        }

        private static Dictionary<string, string> ReadEntries(string snapshot)
        {
            Dictionary<string, string> entries = new();
            using FileStream file = File.OpenRead(snapshot);
            using GZipStream gzip = new(file, CompressionMode.Decompress);
            using TarReader reader = new(gzip);
            while (reader.GetNextEntry() is TarEntry entry)
            {
                using StreamReader contents = new(entry.DataStream!);
                entries.Add(entry.Name, contents.ReadToEnd());
            }

            return entries;
        }
    }
}
