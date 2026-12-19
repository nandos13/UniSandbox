namespace UniSandbox.Tests
{
    internal sealed class ResolvedConfigTests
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
        public void Resolve_TakesTheNewestInstallOfAMajorMinorVersion()
        {
            ResolvedConfig config = Resolve(new[] { "6000.0" });

            Assert.That(config.Problems, Is.Empty);
            Assert.That(config.Editors.Select(editor => editor.MajorMinor), Is.EqualTo(new[] { new UnityMajorMinor(6000, 0) }));
            Assert.That(config.Editors.Select(editor => editor.Install?.Version.ToString()), Is.EqualTo(new[] { "6000.0.85f2" }));
        }

        [Test]
        public void Resolve_PinsAnExactVersion()
        {
            ResolvedConfig config = Resolve(new[] { "6000.0.80f1" });

            Assert.That(config.Problems, Is.Empty);
            Assert.That(config.Editors.Select(editor => editor.MajorMinor), Is.EqualTo(new[] { new UnityMajorMinor(6000, 0) }));
            Assert.That(config.Editors.Select(editor => editor.Install?.Version.ToString()), Is.EqualTo(new[] { "6000.0.80f1" }));
        }

        [Test]
        public void Resolve_SortsEditorsAndMakesTheOldestThePrimary()
        {
            ResolvedConfig config = Resolve(new[] { "6000.5", "2023.2.22f1", "6000.0" });

            Assert.That(config.Problems, Is.Empty);
            Assert.That(config.Editors.Select(editor => editor.MajorMinor.ToString()), Is.EqualTo(new[] { "2023.2", "6000.0", "6000.5" }));
            Assert.That(config.Editors.Select(editor => editor.IsPrimary), Is.EqualTo(new[] { true, false, false }));
        }

        [Test]
        public void Resolve_NamesEachSandboxByItsMajorMinorVersion()
        {
            ResolvedConfig config = Resolve(new[] { "6000.0.85f2" }, sandboxDir: "Build/Sandboxes");

            Assert.That(config.Editors.Select(editor => editor.SandboxFolder), Is.EqualTo(new[]
            {
                Path.Combine(m_root, "Build", "Sandboxes", "6000.0"),
            }));
        }

        [Test]
        public void Resolve_DefaultsTheSandboxDir()
        {
            ResolvedConfig config = Resolve(new[] { "6000.0" });

            Assert.That(config.Editors.Select(editor => editor.SandboxFolder), Is.EqualTo(new[]
            {
                Path.Combine(m_root, ConfigFile.DefaultSandboxDir, "6000.0"),
            }));
        }

        [TestCase("6000.3")]
        [TestCase("6000.0.1f1")]
        public void Resolve_ReportsAnEditorThatIsNotInstalled(string entry)
        {
            ResolvedConfig config = Resolve(new[] { entry });

            Assert.That(config.Editors.Select(editor => editor.Install), Is.EqualTo(new EditorInstall?[] { null }));
            Assert.That(config.Problems, Has.Count.EqualTo(1));
            Assert.That(config.Problems[0], Does.Contain(entry));
        }

        [TestCase("")]
        [TestCase("6000")]
        [TestCase("6000.0.85")]
        [TestCase("latest")]
        public void Resolve_ReportsAnEntryThatIsNeitherKindOfVersion(string entry)
        {
            ResolvedConfig config = Resolve(new[] { entry });

            Assert.That(config.Editors, Is.Empty);
            Assert.That(config.Problems, Has.Count.EqualTo(1));
            Assert.That(config.Problems[0], Does.Contain($"\"{entry}\""));
        }

        [Test]
        public void Resolve_ReportsAMajorMinorVersionListedTwice()
        {
            ResolvedConfig config = Resolve(new[] { "6000.0", "6000.0.80f1" });

            Assert.That(config.Problems, Has.Count.EqualTo(1));
            Assert.That(config.Problems[0], Does.Contain("6000.0"));
        }

        [Test]
        public void Resolve_ReportsEmptySettings()
        {
            ResolvedConfig config = Resolve(Array.Empty<string>(), Array.Empty<string>(), sandboxDir: "");

            Assert.That(config.Problems, Has.Count.EqualTo(3));
        }

        [Test]
        public void Resolve_ReadsEachPackageName()
        {
            CreatePackage("Packages/First", """{ "name": "com.example.first" }""");
            string absolute = Path.Combine(m_root, CreatePackage("Second", """{ "name": "com.example.second" }"""));

            ResolvedConfig config = Resolve(new[] { "6000.0" }, new[] { "Packages/First", absolute });

            Assert.That(config.Problems, Is.Empty);
            Assert.That(config.Packages, Is.EqualTo(new[]
            {
                new ConfiguredPackage(Path.Combine(m_root, "Packages", "First"), "com.example.first"),
                new ConfiguredPackage(absolute, "com.example.second"),
            }));
        }

        [TestCase(null)]
        [TestCase("{}")]
        [TestCase("[]")]
        [TestCase("{")]
        [TestCase("""{ "name": "" }""")]
        [TestCase("""{ "name": 1 }""")]
        public void Resolve_ReportsAPackageWithoutAName(string? manifest)
        {
            CreatePackage("Package", manifest);

            ResolvedConfig config = Resolve(new[] { "6000.0" }, new[] { "Package" });

            Assert.That(config.Packages, Is.EqualTo(new[] { new ConfiguredPackage(Path.Combine(m_root, "Package"), null) }));
            Assert.That(config.Problems, Has.Count.EqualTo(1));
            Assert.That(config.Problems[0], Does.Contain("Package"));
        }

        [Test]
        public void Resolve_ReportsAMissingPackageFolder()
        {
            ResolvedConfig config = Resolve(new[] { "6000.0" }, new[] { "Missing" });

            Assert.That(config.Packages.Select(package => package.Name), Is.EqualTo(new string?[] { null }));
            Assert.That(config.Problems, Has.Count.EqualTo(1));
            Assert.That(config.Problems[0], Does.Contain("Missing"));
        }

        [Test]
        public void Resolve_ReportsTwoPackagesWithTheSameName()
        {
            CreatePackage("First", """{ "name": "com.example.package" }""");
            CreatePackage("Second", """{ "name": "com.example.package" }""");

            ResolvedConfig config = Resolve(new[] { "6000.0" }, new[] { "First", "Second" });

            Assert.That(config.Problems, Has.Count.EqualTo(1));
            Assert.That(config.Problems[0], Does.Contain("com.example.package"));
        }

        [TestCase("Sandboxes")]
        [TestCase("Build/Sandboxes/")]
        public void Resolve_GivesTheSandboxRoot(string sandboxDir)
        {
            ResolvedConfig config = Resolve(new[] { "6000.0" }, sandboxDir: sandboxDir);

            Assert.That(config.SandboxRoot, Is.EqualTo(Path.Combine(m_root, Path.TrimEndingDirectorySeparator(sandboxDir))));
        }

        [TestCase(".", "Sandboxes")]
        [TestCase(".", "Build/Sandboxes")]
        [TestCase("Package", "Package/Sandboxes")]
        public void Resolve_ReportsAPackageFolderThatContainsTheSandboxFolder(string packageFolder, string sandboxDir)
        {
            CreatePackage(packageFolder, """{ "name": "com.example.package" }""");

            ResolvedConfig config = Resolve(new[] { "6000.0" }, new[] { packageFolder }, sandboxDir);

            Assert.That(config.Problems, Has.Count.EqualTo(1));
            Assert.That(config.Problems[0], Does.Contain($"\"{sandboxDir}\""));
        }

        [TestCase(".", "Sandboxes~")]
        [TestCase(".", ".sandboxes")]
        [TestCase(".", "Build~/Sandboxes")]
        [TestCase("Package", "PackageSandboxes")]
        [TestCase("Package", "../Sandboxes")]
        public void Resolve_AllowsASandboxFolderTheEditorWontImport(string packageFolder, string sandboxDir)
        {
            CreatePackage(packageFolder, """{ "name": "com.example.package" }""");

            ResolvedConfig config = Resolve(new[] { "6000.0" }, new[] { packageFolder }, sandboxDir);

            Assert.That(config.Problems, Is.Empty);
        }

        [TestCase(null, true)]
        [TestCase(true, true)]
        [TestCase(false, false)]
        public void Resolve_RunsTestsUnlessTheConfigTurnsThemOff(bool? runTests, bool expected)
        {
            ResolvedConfig config = Resolve(new[] { "6000.0" }, runTests: runTests);

            Assert.That(config.RunTests, Is.EqualTo(expected));
        }

        private ResolvedConfig Resolve(
            IReadOnlyList<string> editors,
            IReadOnlyList<string>? packages = null,
            string? sandboxDir = null,
            bool? runTests = null)
        {
            ConfigFile file = new()
            {
                SandboxDir = sandboxDir,
                Editors = editors,
                Packages = packages ?? new[] { CreatePackage("Package", """{ "name": "com.example.package" }""") },
                RunTests = runTests,
            };
            string[] installed = { "2023.2.22f1", "6000.0.80f1", "6000.0.85f2", "6000.1.0f1", "6000.5.6f1" };
            return ResolvedConfig.Resolve(file, m_root, installed.Select(Install).ToList());

            static EditorInstall Install(string version)
            {
                Assert.That(UnityVersion.TryParse(version, out UnityVersion parsed), Is.True, version);
                string folder = Path.Combine("/Hub", version);
                return new(parsed, folder, Path.Combine(folder, "Editor", "Unity"), Path.Combine(folder, "Editor", "Data"));
            }
        }

        private string CreatePackage(string folder, string? manifest)
        {
            string path = Path.Combine(m_root, folder);
            Directory.CreateDirectory(path);
            if (manifest is not null) File.WriteAllText(Path.Combine(path, "package.json"), manifest);
            return folder;
        }
    }
}
