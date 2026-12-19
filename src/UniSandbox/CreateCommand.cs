using System.CommandLine;

namespace UniSandbox
{
    internal static class CreateCommand
    {
        public static Command Create(Option<FileInfo> configOption)
        {
            Argument<string[]> versionsArgument = new("version")
            {
                Arity = ArgumentArity.ZeroOrMore,
                Description = "The major.minor version of each sandbox to create, such as 6000.0. Without any, " +
                    "every configured editor's sandbox is created.",
            };
            Command command = new(
                "create",
                "Creates each sandbox project, or refreshes one that exists, and imports the configured packages.");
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

                bool succeeded = true;
                foreach (ConfiguredEditor editor in selected)
                {
                    Console.WriteLine();
                    if (CommandHelpers.FindReasonToSkip(config, editor) is string reason)
                    {
                        Console.WriteLine($"{editor.MajorMinor}: skipped, because {reason}");
                        continue;
                    }

                    SandboxResult result = SandboxBuilder.Create(config, editor, "create", runTests: false).Result;
                    if (result == SandboxResult.Ready) continue;

                    succeeded = false;
                    if (result == SandboxResult.Failed && editor.IsPrimary && selected.Count > 1)
                    {
                        Console.Error.WriteLine(
                            $"{editor.MajorMinor}: stopping, because the other sandboxes' snapshots need the " +
                            "primary's .meta files.");
                        break;
                    }
                }

                CommandHelpers.WarnIfSandboxesNotIgnored(config);
                return succeeded ? 0 : 1;
            }
        }
    }
}
