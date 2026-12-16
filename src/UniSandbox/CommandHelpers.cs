using System.CommandLine;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.Versioning;
using System.Text.Json;

namespace UniSandbox
{
    internal static class CommandHelpers
    {
        public static Option<FileInfo> CreateConfigOption()
        {
            Option<FileInfo> option = new("--config")
            {
                HelpName = "path",
                Description = $"The config file to use. Without it, the nearest {ConfigFile.FileName} in the " +
                    "current folder or a parent folder is used.",
                Recursive = true,
            };
            option.AcceptExistingOnly();
            return option;
        }

        public static string? FindConfigPath(FileInfo? configFile) =>
            configFile?.FullName ?? ConfigFile.Find(Environment.CurrentDirectory);

        public static bool TryLoadConfig(string path, [NotNullWhen(true)] out ConfigFile? config)
        {
            try
            {
                config = ConfigFile.Load(path);
                return true;
            }
            catch (JsonException exception)
            {
                Console.Error.WriteLine($"{path}: {exception.Message}");
                config = null;
                return false;
            }
        }

        [SupportedOSPlatform("linux")]
        public static bool TryFindInstalls(out List<EditorInstall> installs)
        {
            List<string> installRoots = EditorDiscovery.GetHubInstallRoots();
            installs = EditorDiscovery.FindInstalls(installRoots);
            if (installs.Count > 0) return true;

            Console.Error.WriteLine("No Unity editors found. Searched:");
            foreach (string root in installRoots) Console.Error.WriteLine($"  {root}");
            return false;
        }

        public static void WriteProblems(IReadOnlyList<string> problems)
        {
            Console.Error.WriteLine("Problems:");
            foreach (string problem in problems) Console.Error.WriteLine($"  {problem}");
        }
    }
}
