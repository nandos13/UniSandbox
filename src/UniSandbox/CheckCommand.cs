using System.CommandLine;

namespace UniSandbox
{
    internal static class CheckCommand
    {
        public static Command Create(Option<FileInfo> configOption)
        {
            Argument<string[]> linesArgument = new("line")
            {
                Arity = ArgumentArity.ZeroOrMore,
                Description = "The version line of each sandbox to check, such as 6000.5. Without any, every " +
                    "configured editor's sandbox is checked.",
            };
            Command command = new(
                "check",
                "Refreshes each sandbox, compiles the configured packages headlessly, and reports any errors.");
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

                if (!CommandHelpers.TryResolveConfig(configFile, out ResolvedConfig? config)) return 1;
                if (!CommandHelpers.TrySelectEditors(config.Editors, lines, out List<ConfiguredEditor> selected))
                    return 1;

                List<(UnityVersionLine Line, string Result)> results = new();
                bool passed = true;
                bool stopped = false;
                foreach (ConfiguredEditor editor in selected)
                {
                    if (stopped)
                    {
                        results.Add((editor.Line, "not checked, because the primary sandbox failed"));
                        continue;
                    }

                    Console.WriteLine();
                    if (CommandHelpers.FindReasonToSkip(config, editor) is string reason)
                    {
                        Console.WriteLine($"{editor.Line}: not checked, because {reason}");
                        results.Add((editor.Line, $"not checked, because {reason}"));
                        passed = false;
                        continue;
                    }

                    SandboxResult result = SandboxBuilder.Create(config, editor, out int assetsWithoutMeta);
                    results.Add((editor.Line, Describe(result, assetsWithoutMeta)));
                    if (result != SandboxResult.Ready || assetsWithoutMeta > 0) passed = false;
                    if (result == SandboxResult.Failed && editor.IsPrimary && selected.Count > 1)
                    {
                        Console.Error.WriteLine(
                            $"{editor.Line}: stopping, because the other sandboxes' snapshots need the primary's " +
                            ".meta files.");
                        stopped = true;
                    }
                }

                CommandHelpers.WarnIfSandboxesNotIgnored(config);

                Console.WriteLine();
                Console.WriteLine("Results:");
                int width = results.Max(entry => entry.Line.ToString().Length);
                foreach ((UnityVersionLine line, string result) in results)
                    Console.WriteLine($"  {line.ToString().PadRight(width)}  {result}");
                return passed ? 0 : 1;

                static string Describe(SandboxResult result, int assetsWithoutMeta)
                {
                    string missingMeta = assetsWithoutMeta == 1
                        ? "1 file or folder has no .meta file"
                        : $"{assetsWithoutMeta} files or folders have no .meta file";
                    return result switch
                    {
                        SandboxResult.Failed => "failed before compiling; see above",
                        SandboxResult.CompileErrors when assetsWithoutMeta > 0 =>
                            $"failed: compile errors, and {missingMeta}",
                        SandboxResult.CompileErrors => "failed: compile errors",
                        _ when assetsWithoutMeta > 0 => $"failed: {missingMeta}",
                        _ => "passed",
                    };
                }
            }
        }
    }
}
