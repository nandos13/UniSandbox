namespace UniSandbox.Tests
{
    internal sealed class TestRunTests
    {
        private const string FailedRun = """
            <?xml version="1.0" encoding="utf-8"?>
            <test-run id="2" testcasecount="4" result="Failed(Child)" total="4" passed="1" failed="2" inconclusive="0" skipped="1">
              <test-suite type="Assembly" name="Example.Package.Tests.dll" result="Failed">
                <test-suite type="TestFixture" name="GreetingTests" result="Failed">
                  <test-case name="Bye_SaysGoodbye" fullname="Example.Tests.GreetingTests.Bye_SaysGoodbye" result="Failed">
                    <failure>
                      <message><![CDATA[  Expected string length 7 but was 3. Strings differ at index 0.
              Expected: "goodbye"
              But was:  "bye"
              -----------^
            ]]></message>
                      <stack-trace><![CDATA[at Example.Tests.GreetingTests.Bye_SaysGoodbye () [0x00000] in /repo/UnityPackage/Tests/GreetingTests.cs:11
            ]]></stack-trace>
                    </failure>
                  </test-case>
                  <test-case name="Hello_SaysHello" fullname="Example.Tests.GreetingTests.Hello_SaysHello" result="Passed" />
                  <test-case name="Ignored_IsSkipped" fullname="Example.Tests.GreetingTests.Ignored_IsSkipped" result="Skipped" label="Ignored">
                    <reason><message><![CDATA[not ready]]></message></reason>
                  </test-case>
                  <test-case name="Throws_Fails" fullname="Example.Tests.GreetingTests.Throws_Fails" result="Failed" label="Error">
                    <failure>
                      <message><![CDATA[System.InvalidOperationException : broken on purpose]]></message>
                      <stack-trace><![CDATA[  at (wrapper managed-to-native) System.Object.Wrapper()
              at Example.Tests.GreetingTests.Throws_Fails () [0x00000] in ./Library/PackageCache/com.example.package@c94b7e4e85ef/Tests/GreetingTests.cs:14 
              at System.Reflection.RuntimeMethodInfo.Invoke (System.Object obj) [0x0006a] in <e8f08145aa174e3d8b6aed21cf587700>:0 ]]></stack-trace>
                    </failure>
                  </test-case>
                </test-suite>
              </test-suite>
            </test-run>
            """;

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
        public void Read_ReadsTheCounts()
        {
            TestRun? run = TestRun.Read(WriteResults(FailedRun));

            Assert.That(run, Is.Not.Null);
            Assert.That((run!.Total, run.Passed, run.Failed, run.NotRun), Is.EqualTo((4, 1, 2, 1)));
        }

        [Test]
        public void Read_ListsEachFailedTest()
        {
            TestRun run = TestRun.Read(WriteResults(FailedRun))!;

            Assert.That(
                run.Failures.Select(failure => failure.Name),
                Is.EqualTo(new[]
                {
                    "Example.Tests.GreetingTests.Bye_SaysGoodbye",
                    "Example.Tests.GreetingTests.Throws_Fails",
                }));
        }

        [Test]
        public void Read_RemovesTheMessagesCommonIndent()
        {
            TestRun run = TestRun.Read(WriteResults(FailedRun))!;

            Assert.That(
                run.Failures[0].Message,
                Is.EqualTo(new[]
                {
                    "Expected string length 7 but was 3. Strings differ at index 0.",
                    "Expected: \"goodbye\"",
                    "But was:  \"bye\"",
                    "-----------^",
                }));
        }

        [Test]
        public void Read_TakesTheLocationFromTheFirstFrameWithAFile()
        {
            TestRun run = TestRun.Read(WriteResults(FailedRun))!;

            Assert.That(
                run.Failures.Select(failure => (failure.FilePath, failure.Line)),
                Is.EqualTo(new (string?, int)[]
                {
                    ("/repo/UnityPackage/Tests/GreetingTests.cs", 11),
                    ("./Library/PackageCache/com.example.package@c94b7e4e85ef/Tests/GreetingTests.cs", 14),
                }));
        }

        [Test]
        public void Read_LeavesOutALocationTheStackTraceDoesNotHave()
        {
            string xml = """
                <test-run total="1" passed="0" failed="1">
                  <test-case fullname="Example.Tests.T.Fails" result="Failed">
                    <failure>
                      <message>failed</message>
                      <stack-trace>at Example.Tests.T.Fails () [0x00000] in &lt;e8f08145aa174e3d8b6aed21cf587700&gt;:0</stack-trace>
                    </failure>
                  </test-case>
                </test-run>
                """;

            TestRun run = TestRun.Read(WriteResults(xml))!;

            Assert.That(run.Failures[0].FilePath, Is.Null);
            Assert.That(run.Failures[0].Message, Is.EqualTo(new[] { "failed" }));
        }

        [Test]
        public void Read_ReadsARunWithoutTests()
        {
            TestRun? run = TestRun.Read(WriteResults("""<test-run total="0" passed="0" failed="0" />"""));

            Assert.That(run, Is.Not.Null);
            Assert.That((run!.Total, run.Failures.Count), Is.EqualTo((0, 0)));
        }

        [TestCase("")]
        [TestCase("<test-run")]
        [TestCase("""<test-suite total="0" passed="0" failed="0" />""")]
        [TestCase("""<test-run total="1" passed="1" />""")]
        [TestCase("""<test-run total="many" passed="0" failed="0" />""")]
        public void Read_ReturnsNullForAnythingElse(string xml)
        {
            Assert.That(TestRun.Read(WriteResults(xml)), Is.Null);
        }

        [Test]
        public void Read_ReturnsNullWithoutAFile()
        {
            Assert.That(TestRun.Read(Path.Combine(m_root, "missing.xml")), Is.Null);
        }

        [TestCase(0, "0 tests")]
        [TestCase(1, "1 test")]
        [TestCase(13, "13 tests")]
        public void CountTests_PluralizesTests(int count, string expected)
        {
            Assert.That(TestRun.CountTests(count), Is.EqualTo(expected));
        }

        private string WriteResults(string xml)
        {
            string path = Path.Combine(m_root, "results.xml");
            File.WriteAllText(path, xml);
            return path;
        }
    }
}
