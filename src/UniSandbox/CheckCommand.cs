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
            Option<bool> testsOption = new("--tests")
            {
                Description = "Runs the EditMode tests, even if the config turns them off.",
            };
            Option<bool> noTestsOption = new("--no-tests")
            {
                Description = "Only compiles the packages, without running their tests.",
            };
            Command command = new(
                "check",
                "Refreshes each sandbox, compiles the configured packages headlessly, runs their EditMode tests, and " +
                "reports any failures.");
            command.Arguments.Add(versionsArgument);
            command.Options.Add(testsOption);
            command.Options.Add(noTestsOption);
            command.Validators.Add(result =>
            {
                if (result.GetValue(testsOption) && result.GetValue(noTestsOption))
                    result.AddError("Use either --tests or --no-tests, not both.");
            });
            command.SetAction(parseResult => Execute(
                parseResult.GetValue(versionsArgument) ?? Array.Empty<string>(),
                parseResult.GetValue(testsOption),
                parseResult.GetValue(noTestsOption),
                parseResult.GetValue(configOption)));
            return command;

            static int Execute(string[] versions, bool tests, bool noTests, FileInfo? configFile)
            {
                if (!OperatingSystem.IsLinux())
                {
                    Console.Error.WriteLine("Finding Unity editors is only supported on Linux so far.");
                    return 1;
                }

                if (!CommandHelpers.TryResolveConfig(configFile, out ResolvedConfig? config)) return 1;
                if (!CommandHelpers.TrySelectEditors(config.Editors, versions, out List<ConfiguredEditor> selected))
                    return 1;

                bool runTests = tests || (!noTests && config.RunTests);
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

                    SandboxReport report = SandboxBuilder.Create(config, editor, "check", runTests);
                    results.Add((editor.MajorMinor, Describe(report)));
                    if (report.Result != SandboxResult.Ready || report.AssetsWithoutMeta > 0) passed = false;
                    if (report.Result == SandboxResult.Failed && editor.IsPrimary && selected.Count > 1)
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

                static string Describe(SandboxReport report)
                {
                    int assetsWithoutMeta = report.AssetsWithoutMeta;
                    string missingMeta = assetsWithoutMeta == 1
                        ? "1 file or folder has no .meta file"
                        : $"{assetsWithoutMeta} files or folders have no .meta file";
                    string andMissingMeta = assetsWithoutMeta > 0 ? $", and {missingMeta}" : "";
                    TestRun? tests = report.Tests;
                    return report.Result switch
                    {
                        SandboxResult.Failed => "failed; see above",
                        SandboxResult.CompileErrors => $"failed: compile errors{andMissingMeta}",
                        SandboxResult.TestsFailed =>
                            $"failed: {tests!.Failed} of {TestRun.CountTests(tests.Total)}{andMissingMeta}",
                        _ when assetsWithoutMeta > 0 => $"failed: {missingMeta}",
                        _ => $"passed, {DescribeTests(tests)}{(report.ToolFailed ? ", with warnings; see above" : "")}",
                    };

                    static string DescribeTests(TestRun? tests)
                    {
                        if (tests is null) return "tests not run";
                        if (tests.Total == 0) return "no tests";
                        string skipped = tests.NotRun > 0 ? $", {tests.NotRun} skipped" : "";
                        return TestRun.CountTests(tests.Passed) + skipped;
                    }
                }
            }
        }
    }
}
