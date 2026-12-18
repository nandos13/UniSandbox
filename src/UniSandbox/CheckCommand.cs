using System.CommandLine;

namespace UniSandbox
{
    internal static class CheckCommand
    {
        public static Command Create(Option<FileInfo> configOption)
        {
            Argument<string[]> versionsArgument = new("version")
            {
                Arity = ArgumentArity.ZeroOrMore,
                Description = "The major.minor version of each sandbox to check, such as 6000.5. Without any, " +
                    "every configured editor's sandbox is checked.",
            };
            Command command = new(
                "check",
                "Refreshes each sandbox, compiles the configured packages headlessly, and reports any errors.");
            command.Arguments.Add(versionsArgument);
            command.SetAction(parseResult => Execute(
                parseResult.GetValue(versionsArgument) ?? Array.Empty<string>(), parseResult.GetValue(configOption)));
            return command;

            static int Execute(string[] versions, FileInfo? configFile)
            {
                if (!OperatingSystem.IsLinux())
                {
                    Console.Error.WriteLine("Finding Unity editors is only supported on Linux so far.");
                    return 1;
                }

                if (!CommandHelpers.TryResolveConfig(configFile, out ResolvedConfig? config)) return 1;
                if (!CommandHelpers.TrySelectEditors(config.Editors, versions, out List<ConfiguredEditor> selected))
                    return 1;

                List<(UnityMajorMinor MajorMinor, string Result)> results = new();
                bool passed = true;
                bool stopped = false;
                foreach (ConfiguredEditor editor in selected)
                {
                    if (stopped)
                    {
                        results.Add((editor.MajorMinor, "not checked, because the primary sandbox failed"));
                        continue;
                    }

                    Console.WriteLine();
                    if (CommandHelpers.FindReasonToSkip(config, editor) is string reason)
                    {
                        Console.WriteLine($"{editor.MajorMinor}: not checked, because {reason}");
                        results.Add((editor.MajorMinor, $"not checked, because {reason}"));
                        passed = false;
                        continue;
                    }

                    SandboxResult result = SandboxBuilder.Create(
                        config, editor, "check", out int assetsWithoutMeta, out bool toolFailed);
                    results.Add((editor.MajorMinor, Describe(result, assetsWithoutMeta, toolFailed)));
                    if (result != SandboxResult.Ready || assetsWithoutMeta > 0) passed = false;
                    if (result == SandboxResult.Failed && editor.IsPrimary && selected.Count > 1)
                    {
                        Console.Error.WriteLine(
                            $"{editor.MajorMinor}: stopping, because the other sandboxes' snapshots need the " +
                            "primary's .meta files.");
                        stopped = true;
                    }
                }

                CommandHelpers.WarnIfSandboxesNotIgnored(config);

                Console.WriteLine();
                Console.WriteLine("Results:");
                int width = results.Max(entry => entry.MajorMinor.ToString().Length);
                foreach ((UnityMajorMinor majorMinor, string result) in results)
                    Console.WriteLine($"  {majorMinor.ToString().PadRight(width)}  {result}");
                return passed ? 0 : 1;

                static string Describe(SandboxResult result, int assetsWithoutMeta, bool toolFailed)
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
                        _ when toolFailed => "passed, with warnings; see above",
                        _ => "passed",
                    };
                }
            }
        }
    }
}
