namespace UniSandbox
{
    internal static class EditorLog
    {
        public const string PackageErrorHeader = "An error occurred while resolving packages:";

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
    }
}
