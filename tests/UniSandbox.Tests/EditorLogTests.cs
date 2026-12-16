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

        [Test]
        public void HasCompileFailure_IsTrueWhenTheLogSaysSo()
        {
            string log = WriteLog("""
                Total cache size 24779908
                Scripts have compiler errors.
                info: Microsoft.Hosting.Lifetime[0]
                """);

            Assert.That(EditorLog.HasCompileFailure(log), Is.True);
        }

        [Test]
        public void HasCompileFailure_IsFalseForACleanLog()
        {
            string log = WriteLog("""
                [ScriptCompilation] Requested script compilation because: Assembly Definition File(s) changed
                Exiting batchmode successfully now!
                """);

            Assert.That(EditorLog.HasCompileFailure(log), Is.False);
        }

        [Test]
        public void HasCompileFailure_IsFalseWithoutALog()
        {
            Assert.That(EditorLog.HasCompileFailure(Path.Combine(m_root, "missing.log")), Is.False);
        }

        [Test]
        public void FindCompilerMessages_ReturnsEachErrorOnce()
        {
            string log = WriteLog("""
                [191/200    0s] Csc Library/Bee/artifacts/2400b0aE.dag/Example.Package.dll (+2 others)
                /repo/UnityPackage/Runtime/Greeting.cs(5,48): error CS1002: ; expected
                ## Script Compilation Error for: Csc Library/Bee/artifacts/2400b0aE.dag/Example.Package.dll (+2 others)
                /repo/UnityPackage/Runtime/Greeting.cs(5,48): error CS1002: ; expected
                Library/PackageCache/com.example.harness@3b0f37b0c1cf/Runtime/Uses.cs(7,9): error CS0103: No 'X'
                /repo/UnityPackage/Runtime/Greeting.cs(5,48): error CS1002: ; expected
                Scripts have compiler errors.
                """);

            Assert.That(EditorLog.FindCompilerMessages(log), Is.EqualTo(new[]
            {
                new CompilerMessage(true, "/repo/UnityPackage/Runtime/Greeting.cs", "(5,48): error CS1002: ; expected"),
                new CompilerMessage(
                    true,
                    "Library/PackageCache/com.example.harness@3b0f37b0c1cf/Runtime/Uses.cs",
                    "(7,9): error CS0103: No 'X'"),
            }));
        }

        [Test]
        public void FindCompilerMessages_ReadsAnAnalyzerError()
        {
            string log = WriteLog("Assets/Probe.cs(3,17): error UNIRES001: Unclosed brace");

            Assert.That(EditorLog.FindCompilerMessages(log), Is.EqualTo(new[]
            {
                new CompilerMessage(true, "Assets/Probe.cs", "(3,17): error UNIRES001: Unclosed brace"),
            }));
        }

        [Test]
        public void FindCompilerMessages_ReadsAMessageWithoutALocation()
        {
            string log = WriteLog("""
                error CS0006: Metadata file 'Missing.dll' could not be found
                warning CS8785: Generator 'ThrowingGenerator' failed to generate source. Exception was of type 'E'
                """);

            Assert.That(EditorLog.FindCompilerMessages(log), Is.EqualTo(new[]
            {
                new CompilerMessage(true, null, "error CS0006: Metadata file 'Missing.dll' could not be found"),
                new CompilerMessage(
                    false,
                    null,
                    "warning CS8785: Generator 'ThrowingGenerator' failed to generate source. Exception was of type 'E'"),
            }));
        }

        [TestCase("warning CS8784: Generator 'G' failed to initialize.")]
        [TestCase("warning CS8785: Generator 'G' failed to generate source.")]
        [TestCase("warning CS8032: An instance of analyzer A cannot be created from /x/A.dll : Could not load file.")]
        [TestCase("warning AD0001: Analyzer 'A' threw an exception of type 'System.Exception'.")]
        [TestCase("/repo/Package/A.cs(1,2): warning AD0001: Analyzer 'A' threw an exception.")]
        public void FindCompilerMessages_ReadsAGeneratorOrAnalyzerFailure(string line)
        {
            Assert.That(EditorLog.FindCompilerMessages(WriteLog(line)).Single().IsError, Is.False);
        }

        [TestCase("/repo/UnityPackage/Runtime/Greeting.cs(7,43): warning CS0168: The variable 'unused' is unused")]
        [TestCase("warning CS0618: 'Old' is obsolete")]
        [TestCase("Curl error 42: Callback aborted")]
        [TestCase("[Licensing::Module] Error: Access token is unavailable; failed to update")]
        [TestCase("## Script Compilation Error for: Csc Library/Bee/artifacts/2400b0aE.dag/Example.Package.dll")]
        [TestCase("\t\t\tLogAssemblyErrors (0ms)")]
        public void FindCompilerMessages_IgnoresOtherLines(string line)
        {
            Assert.That(EditorLog.FindCompilerMessages(WriteLog(line)), Is.Empty);
        }

        [Test]
        public void FindCompilerMessages_ReturnsNothingWithoutALog()
        {
            Assert.That(EditorLog.FindCompilerMessages(Path.Combine(m_root, "missing.log")), Is.Empty);
        }

        private string WriteLog(string text)
        {
            string path = Path.Combine(m_root, "Editor.log");
            File.WriteAllText(path, text);
            return path;
        }
    }
}
