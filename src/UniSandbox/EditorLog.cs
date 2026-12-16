using System.Text.RegularExpressions;

namespace UniSandbox
{
    internal static partial class EditorLog
    {
        public const string PackageErrorHeader = "An error occurred while resolving packages:";
        public const string CompileFailureLine = "Scripts have compiler errors.";

        public static List<string> FindPackageErrors(string logPath)
        {
            List<string> errors = new();
            if (!File.Exists(logPath)) return errors;

            bool inReport = false;
            foreach (string line in File.ReadLines(logPath))
            {
                if (line.StartsWith(PackageErrorHeader, StringComparison.Ordinal)) inReport = true;
                else if (!line.StartsWith(' ')) inReport = false;

                if (inReport) errors.Add(line);
            }

            return errors;
        }

        public static bool HasCompileFailure(string logPath) =>
            File.Exists(logPath) && File.ReadLines(logPath).Any(line => line == CompileFailureLine);

        public static List<CompilerMessage> FindCompilerMessages(string logPath)
        {
            List<CompilerMessage> messages = new();
            if (!File.Exists(logPath)) return messages;

            HashSet<string> seen = new(StringComparer.Ordinal);
            foreach (string line in File.ReadLines(logPath))
            {
                Match match = CompilerMessagePattern().Match(line);
                if (!match.Success) continue;

                bool isError = match.Groups["severity"].ValueSpan is "error";
                if (!isError && !IsToolFailure(match.Groups["id"].Value)) continue;
                if (!seen.Add(line)) continue;

                Group file = match.Groups["file"];
                messages.Add(new(isError, file.Success ? file.Value : null, line[(file.Success ? file.Length : 0)..]));
            }

            return messages;

            // A generator that failed to initialise or threw, an analyzer that couldn't be created from its DLL, and
            // an analyzer that threw. The compiler reports each as a warning, and code they provide is then missing.
            static bool IsToolFailure(string id) => id is "CS8784" or "CS8785" or "CS8032" or "AD0001";
        }

        [GeneratedRegex(@"\A(?:(?<file>.+?)\([0-9]+,[0-9]+\): )?(?<severity>error|warning) (?<id>[A-Za-z]+[0-9]+): ")]
        private static partial Regex CompilerMessagePattern();
    }
}
