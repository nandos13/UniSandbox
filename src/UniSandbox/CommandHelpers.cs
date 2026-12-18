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
                string location = exception.LineNumber is long line
                    ? $"({line + 1},{(exception.BytePositionInLine ?? 0) + 1})"
                    : "";
                Console.Error.WriteLine($"{GetDisplayPath(path)}{location}: {exception.Message}");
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
            ConfiguredEditor? editor = UnityMajorMinor.TryParse(text, out UnityMajorMinor majorMinor)
                ? editors.Find(candidate => candidate.MajorMinor == majorMinor)
                : null;
            if (editor is null)
            {
                Console.Error.WriteLine(
                    $"\"{text}\" isn't a configured major.minor version. Configured: " +
                    string.Join(", ", editors.Select(candidate => candidate.MajorMinor)));
            }

            return editor;
        }

        public static bool TrySelectEditors(
            List<ConfiguredEditor> editors, IReadOnlyCollection<string> versions, out List<ConfiguredEditor> selected)
        {
            HashSet<ConfiguredEditor> found = new();
            bool allFound = true;
            foreach (string text in versions)
            {
                ConfiguredEditor? editor = FindEditor(editors, text);
                if (editor is null) allFound = false;
                else found.Add(editor);
            }

            selected = versions.Count == 0 ? new(editors) : editors.FindAll(found.Contains);
            return allFound;
        }

        public static string? FindReasonToSkip(ResolvedConfig config, ConfiguredEditor editor)
        {
            if (SandboxLock.IsOpen(editor.SandboxFolder)) return "its sandbox is open in an editor";
            if (editor.IsPrimary && FindOtherOpenLiveSandbox(config, editor) is ConfiguredEditor other)
                return $"{other.MajorMinor}'s sandbox is open with the live package folders";
            return null;
        }

        public static void WarnIfSandboxesNotIgnored(ResolvedConfig config)
        {
            if (!Directory.Exists(config.SandboxRoot) || Git.IsIgnored(config.SandboxRoot) != false) return;

            Console.Error.WriteLine();
            Console.Error.WriteLine(
                $"Warning: git doesn't ignore {GetDisplayPath(config.SandboxRoot)}. Add it to " +
                "your .gitignore, so the sandboxes are never committed.");
        }

        public static string GetDisplayPath(string path) => Path.GetRelativePath(Environment.CurrentDirectory, path);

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
