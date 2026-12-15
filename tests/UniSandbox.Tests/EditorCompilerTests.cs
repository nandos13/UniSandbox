using System.Runtime.Versioning;

namespace UniSandbox.Tests
{
    [SupportedOSPlatform("linux")]
    internal sealed class EditorCompilerTests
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
        public void Find_UsesTheDotNetSdkRoslynLayout()
        {
            string csc = CreateFile("DotNetSdkRoslyn", "csc.dll");

            Assert.That(EditorCompiler.Find(m_data)?.CscPath, Is.EqualTo(csc));
        }

        [Test]
        public void Find_UsesTheHighestDotNetSdk()
        {
            CreateFile("DotNetSdk", "sdk", "8.0.99", "Roslyn", "bincore", "csc.dll");
            string csc = CreateFile("DotNetSdk", "sdk", "8.0.318", "Roslyn", "bincore", "csc.dll");
            Directory.CreateDirectory(Path.Combine(m_data, "DotNetSdk", "sdk", "NuGetFallbackFolder"));

            Assert.That(EditorCompiler.Find(m_data)?.CscPath, Is.EqualTo(csc));
        }

        [Test]
        public void Find_PrefersDotNetSdkRoslyn()
        {
            string csc = CreateFile("DotNetSdkRoslyn", "csc.dll");
            CreateFile("DotNetSdk", "sdk", "8.0.318", "Roslyn", "bincore", "csc.dll");

            Assert.That(EditorCompiler.Find(m_data)?.CscPath, Is.EqualTo(csc));
        }

        [Test]
        public void Find_ReturnsNullWithoutACompiler()
        {
            CreateFile("NetCoreRuntime", "dotnet");

            Assert.That(EditorCompiler.Find(m_data), Is.Null);
        }

        [Test]
        public void Find_ReadsTheBundledRuntime()
        {
            CreateFile("DotNetSdkRoslyn", "csc.dll");
            string dotnet = CreateFile("NetCoreRuntime", "dotnet");
            Directory.CreateDirectory(Path.Combine(m_data, "NetCoreRuntime", "shared", "Microsoft.NETCore.App", "6.0.21"));

            EditorCompiler? compiler = EditorCompiler.Find(m_data);

            Assert.That(compiler?.DotnetPath, Is.EqualTo(dotnet));
            Assert.That(compiler?.RuntimeVersion, Is.EqualTo("6.0.21"));
        }

        [Test]
        public void Find_LeavesMissingOrUnreadablePartsNull()
        {
            CreateFile("DotNetSdkRoslyn", "csc.dll");
            CreateFile("DotNetSdkRoslyn", "Microsoft.CodeAnalysis.CSharp.dll");

            EditorCompiler? compiler = EditorCompiler.Find(m_data);

            Assert.That(compiler, Is.Not.Null);
            Assert.That(compiler!.RoslynVersion, Is.Null);
            Assert.That(compiler.DotnetPath, Is.Null);
            Assert.That(compiler.RuntimeVersion, Is.Null);
        }

        [TestCase("4.3.1-3.22526.13+41a5af9d2c459a06c0795bf21a1c046200f375bf", "4.3.1")]
        [TestCase("4.10.0-3.25064.8+85262f5f51be12867c1c2776d7a2be55251c04be", "4.10.0")]
        [TestCase("4.12.0", "4.12.0")]
        [TestCase("4.12.0+abc", "4.12.0")]
        [TestCase("", null)]
        [TestCase(null, null)]
        public void StripVersionSuffix_KeepsTheReleaseNumber(string? informationalVersion, string? expected)
        {
            Assert.That(EditorCompiler.StripVersionSuffix(informationalVersion), Is.EqualTo(expected));
        }

        private string CreateFile(params string[] pathParts)
        {
            string path = Path.Combine(m_data, Path.Combine(pathParts));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, "");
            return path;
        }
    }
}
