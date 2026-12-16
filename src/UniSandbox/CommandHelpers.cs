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

        [SupportedOSPlatform("linux")]
        public static bool TryResolveConfig(FileInfo? configFile, [NotNullWhen(true)] out ResolvedConfig? config)
        {
            config = null;
            string? configPath = FindConfigPath(configFile);
            if (configPath is null)
            {
                Console.Error.WriteLine(
                    $"No {ConfigFile.FileName} found in {Environment.CurrentDirectory} or its parent folders.");
                return false;
            }

            if (!TryLoadConfig(configPath, out ConfigFile? file)) return false;
            if (!TryFindInstalls(out List<EditorInstall> installs)) return false;

            ResolvedConfig resolved = ResolvedConfig.Resolve(file, Path.GetDirectoryName(configPath)!, installs);
            Console.WriteLine($"Config: {configPath}");
            if (resolved.Problems.Count > 0)
            {
                Console.Error.WriteLine();
                WriteProblems(resolved.Problems);
                return false;
            }

            config = resolved;
            return true;
        }

        public static ConfiguredEditor? FindEditor(List<ConfiguredEditor> editors, string text)
        {
            ConfiguredEditor? editor = UnityVersionLine.TryParse(text, out UnityVersionLine line)
                ? editors.Find(candidate => candidate.Line == line)
                : null;
            if (editor is null)
            {
                Console.Error.WriteLine(
                    $"\"{text}\" isn't a configured version line. Configured: " +
                    string.Join(", ", editors.Select(candidate => candidate.Line)));
            }

            return editor;
        }

        public static ConfiguredEditor? FindOtherOpenLiveSandbox(ResolvedConfig config, ConfiguredEditor editor)
        {
            foreach (ConfiguredEditor other in config.Editors)
            {
                if (other != editor
                    && SandboxLock.IsOpen(other.SandboxFolder)
                    && SandboxManifest.UsesLiveFolders(SandboxManifest.GetPath(other.SandboxFolder)))
                    return other;
            }

            return null;
        }

        public static void WriteProblems(IReadOnlyList<string> problems)
        {
            Console.Error.WriteLine("Problems:");
            foreach (string problem in problems) Console.Error.WriteLine($"  {problem}");
        }
    }
}
