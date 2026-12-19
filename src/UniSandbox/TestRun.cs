using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace UniSandbox
{
    internal sealed partial record TestRun(int Total, int Passed, int Failed, List<TestFailure> Failures)
    {
        public int NotRun => Total - Passed - Failed;

        public static string CountTests(int count) => count == 1 ? "1 test" : $"{count} tests";

        public static TestRun? Read(string path)
        {
            if (!File.Exists(path)) return null;

            XElement? root;
            try
            {
                root = XDocument.Load(path).Root;
            }
            catch (XmlException)
            {
                return null;
            }

            if (root?.Name != "test-run"
                || !TryGetCount(root, "total", out int total)
                || !TryGetCount(root, "passed", out int passed)
                || !TryGetCount(root, "failed", out int failed))
                return null;

            List<TestFailure> failures = new();
            foreach (XElement testCase in root.Descendants("test-case"))
            {
                if (!((string?)testCase.Attribute("result") ?? "").StartsWith("Failed", StringComparison.Ordinal))
                    continue;

                XElement? failure = testCase.Element("failure");
                (string? filePath, int line) = FindLocation(failure?.Element("stack-trace")?.Value);
                failures.Add(new(
                    (string?)testCase.Attribute("fullname") ?? "?",
                    filePath,
                    line,
                    GetMessageLines(failure?.Element("message")?.Value)));
            }

            return new(total, passed, failed, failures);

            static bool TryGetCount(XElement element, string name, out int count) =>
                int.TryParse((string?)element.Attribute(name), NumberStyles.None, CultureInfo.InvariantCulture, out count);

            static (string? FilePath, int Line) FindLocation(string? stackTrace)
            {
                foreach (string frame in (stackTrace ?? "").Split('\n'))
                {
                    Match match = StackFramePattern().Match(frame.TrimEnd());
                    if (match.Success
                        && int.TryParse(match.Groups["line"].ValueSpan, CultureInfo.InvariantCulture, out int line))
                        return (match.Groups["file"].Value, line);
                }

                return (null, 0);
            }

            // NUnit indents every line of a message, and its expected-and-actual lines line up with a caret line.
            static List<string> GetMessageLines(string? message)
            {
                List<string> lines = (message ?? "").Split('\n').Select(line => line.TrimEnd()).ToList();
                while (lines.Count > 0 && lines[^1].Length == 0) lines.RemoveAt(lines.Count - 1);
                while (lines.Count > 0 && lines[0].Length == 0) lines.RemoveAt(0);

                int indent = lines
                    .Where(line => line.Length > 0)
                    .Select(line => line.Length - line.TrimStart().Length)
                    .DefaultIfEmpty(0)
                    .Min();
                return lines.Select(line => line.Length == 0 ? line : line[indent..]).ToList();
            }
        }

        // A frame with a source file, such as "at Example.Tests.GreetingTests.Bye () [0x00000] in
        // ./Library/PackageCache/com.example.package@c94b7e4e85ef/Tests/GreetingTests.cs:11". A frame without one
        // ends "in <e8f08145aa174e3d8b6aed21cf587700>:0".
        [GeneratedRegex(@"\bin (?<file>[^<].*):(?<line>[0-9]+)\z")]
        private static partial Regex StackFramePattern();
    }

    internal sealed record TestFailure(string Name, string? FilePath, int Line, List<string> Message);
}
