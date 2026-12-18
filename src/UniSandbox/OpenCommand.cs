using System.CommandLine;

namespace UniSandbox
{
    internal static class OpenCommand
    {
        public static Command Create(Option<FileInfo> configOption)
        {
            Argument<string?> versionArgument = new("version")
            {
                Arity = ArgumentArity.ZeroOrOne,
                Description = "The major.minor version of the sandbox to open, such as 6000.5. Without one, the " +
                    "primary sandbox is opened.",
            };
            Option<bool> liveOption = new("--live")
            {
                Description = "Use the package folders themselves instead of snapshots, for code that only this " +
                    "editor version compiles. The editor may write .meta files into them in its own format.",
            };
            Command command = new(
                "open",
                "Refreshes a sandbox, creating it if needed, then opens it in its Unity editor.");
            command.Arguments.Add(versionArgument);
            command.Options.Add(liveOption);
            command.SetAction(parseResult => Execute(
                parseResult.GetValue(versionArgument),
                parseResult.GetValue(liveOption),
                parseResult.GetValue(configOption)));
            return command;

            static int Execute(string? version, bool live, FileInfo? configFile)
            {
                if (!OperatingSystem.IsLinux())
                {
                    Console.Error.WriteLine("Finding Unity editors is only supported on Linux so far.");
                    return 1;
                }

                if (!CommandHelpers.TryResolveConfig(configFile, out ResolvedConfig? config)) return 1;

                ConfiguredEditor? editor = version is null
                    ? config.Editors.Find(candidate => candidate.IsPrimary)
                    : CommandHelpers.FindEditor(config.Editors, version);
                if (editor is null) return 1;

                Console.WriteLine();
                string displayFolder = CommandHelpers.GetDisplayPath(editor.SandboxFolder);
                if (SandboxLock.IsOpen(editor.SandboxFolder))
                {
                    Console.Error.WriteLine($"{editor.MajorMinor}: {displayFolder} is already open in an editor.");
                    return 1;
                }

                bool useLive = live || editor.IsPrimary;
                if (useLive && CommandHelpers.FindOtherOpenLiveSandbox(config, editor) is ConfiguredEditor other)
                {
                    Console.Error.WriteLine(
                        $"{editor.MajorMinor}: {other.MajorMinor}'s sandbox is open with the live package folders. Close that " +
                        "editor first, so that only one editor at a time writes .meta files into your packages.");
                    return 1;
                }

                if (live && !editor.IsPrimary) WriteLiveWarning(editor.MajorMinor);
                if (!SandboxBuilder.Prepare(config, editor, useLive, "create", out _)) return 1;

                EditorInstall install = SandboxBuilder.GetInstall(editor);
                string logPath = SandboxBuilder.GetLogPath(editor.SandboxFolder, "unisandbox-editor.log");
                Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
                if (!EditorProcess.TryLaunch(install, logPath, out int exitCode, "-projectPath", editor.SandboxFolder))
                {
                    Console.Error.WriteLine(
                        $"{editor.MajorMinor}: the editor exited with code {exitCode}. Its log: {logPath}");
                    return 1;
                }

                Console.WriteLine($"{editor.MajorMinor}: opening {displayFolder} in {install.Version}. Its log: {logPath}");
                return 0;

                static void WriteLiveWarning(UnityMajorMinor majorMinor)
                {
                    Console.Error.WriteLine(
                        $"{majorMinor}: warning: with --live, this editor uses your package folders, so it may write " +
                        ".meta files into them in its own format.");
                    Console.Error.WriteLine(
                        "    Before you commit, check git status for .meta changes. If you fix one, keep its guid.");
                    Console.Error.WriteLine("    The next open or create without --live puts the snapshots back.");
                }
            }
        }
    }
}
