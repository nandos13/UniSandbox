using System.CommandLine;

namespace UniSandbox
{
    internal static class CreateCommand
    {
        public static Command Create(Option<FileInfo> configOption)
        {
            Argument<string[]> linesArgument = new("line")
            {
                Arity = ArgumentArity.ZeroOrMore,
                Description = "The version line of each sandbox to create, such as 6000.0. Without any, every " +
                    "configured editor's sandbox is created.",
            };
            Command command = new(
                "create",
                "Creates each sandbox project, or refreshes one that exists, and imports the configured packages.");
            command.Arguments.Add(linesArgument);
            command.SetAction(parseResult => Execute(
                parseResult.GetValue(linesArgument) ?? Array.Empty<string>(), parseResult.GetValue(configOption)));
            return command;

            static int Execute(string[] lines, FileInfo? configFile)
            {
                if (!OperatingSystem.IsLinux())
                {
                    Console.Error.WriteLine("Finding Unity editors is only supported on Linux so far.");
                    return 1;
                }

                string? configPath = CommandHelpers.FindConfigPath(configFile);
                if (configPath is null)
                {
                    Console.Error.WriteLine(
                        $"No {ConfigFile.FileName} found in {Environment.CurrentDirectory} or its parent folders.");
                    return 1;
                }

                if (!CommandHelpers.TryLoadConfig(configPath, out ConfigFile? config)) return 1;
                if (!CommandHelpers.TryFindInstalls(out List<EditorInstall> installs)) return 1;

                ResolvedConfig resolved = ResolvedConfig.Resolve(config, Path.GetDirectoryName(configPath)!, installs);
                Console.WriteLine($"Config: {configPath}");
                if (resolved.Problems.Count > 0)
                {
                    Console.Error.WriteLine();
                    CommandHelpers.WriteProblems(resolved.Problems);
                    return 1;
                }

                if (!TrySelectEditors(resolved.Editors, lines, out List<ConfiguredEditor> selected)) return 1;

                bool succeeded = true;
                foreach (ConfiguredEditor editor in selected)
                {
                    Console.WriteLine();
                    if (SandboxBuilder.Create(resolved, editor)) continue;

                    succeeded = false;
                    if (editor.IsPrimary && selected.Count > 1)
                    {
                        Console.Error.WriteLine(
                            $"{editor.Line}: stopping, because the other sandboxes' snapshots need the primary's " +
                            ".meta files.");
                        break;
                    }
                }

                if (Directory.Exists(resolved.SandboxRoot) && Git.IsIgnored(resolved.SandboxRoot) == false)
                {
                    Console.Error.WriteLine();
                    Console.Error.WriteLine(
                        $"Warning: git doesn't ignore {Path.GetRelativePath(resolved.Folder, resolved.SandboxRoot)}. " +
                        "Add it to your .gitignore, so the sandboxes are never committed.");
                }

                return succeeded ? 0 : 1;

                static bool TrySelectEditors(
                    List<ConfiguredEditor> editors, string[] lines, out List<ConfiguredEditor> selected)
                {
                    if (lines.Length == 0)
                    {
                        selected = editors;
                        return true;
                    }

                    selected = new();
                    bool allFound = true;
                    foreach (string text in lines)
                    {
                        ConfiguredEditor? editor = UnityVersionLine.TryParse(text, out UnityVersionLine line)
                            ? editors.Find(candidate => candidate.Line == line)
                            : null;
                        if (editor is null)
                        {
                            Console.Error.WriteLine(
                                $"\"{text}\" isn't a configured version line. Configured: " +
                                string.Join(", ", editors.Select(candidate => candidate.Line)));
                            allFound = false;
                        }
                        else if (!selected.Contains(editor)) selected.Add(editor);
                    }

                    return allFound;
                }
            }
        }
    }
}
