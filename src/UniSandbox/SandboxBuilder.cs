using System.Diagnostics;

namespace UniSandbox
{
    internal static class SandboxBuilder
    {
        public static string GetLogPath(string sandboxFolder, string fileName) =>
            Path.Combine(sandboxFolder, "Logs", fileName);

        public static SandboxReport Create(
            ResolvedConfig config, ConfiguredEditor editor, string commandName, bool runTests)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            if (!Prepare(config, editor, live: editor.IsPrimary, commandName, out int assetsWithoutMeta))
                return new(SandboxResult.Failed, assetsWithoutMeta, ToolFailed: false, Tests: null);

            string sandbox = editor.SandboxFolder;
            string logPath = GetLogPath(sandbox, "unisandbox-import.log");
            string resultsPath = GetLogPath(sandbox, "unisandbox-tests.xml");
            int exitCode;
            if (runTests)
            {
                Console.WriteLine($"{editor.MajorMinor}: importing packages and running tests");
                if (File.Exists(resultsPath)) File.Delete(resultsPath);

                // -runTests imports and compiles first, then exits once the tests have run. With -quit, the editor
                // exits before running them.
                exitCode = RunEditor(
                    editor,
                    logPath,
                    "-projectPath", sandbox,
                    "-runTests",
                    "-testPlatform", "EditMode",
                    "-testResults", resultsPath);
            }
            else
            {
                Console.WriteLine($"{editor.MajorMinor}: importing packages");
                exitCode = RunEditor(editor, logPath, "-quit", "-projectPath", sandbox);
            }

            List<CompilerMessage> messages = EditorLog.FindCompilerMessages(logPath);
            TestRun? tests = runTests ? TestRun.Read(resultsPath) : null;

            SandboxResult result = SandboxResult.Ready;
            if (exitCode != 0 && EditorLog.HasCompileFailure(logPath))
            {
                result = SandboxResult.CompileErrors;
                Console.Error.WriteLine($"{editor.MajorMinor}: the code doesn't compile. Its log: {logPath}");
                WriteMessages(config, sandbox, messages.FindAll(message => message.IsError));
            }
            else if (tests is { Failed: > 0 })
            {
                result = SandboxResult.TestsFailed;
                Console.Error.WriteLine(
                    $"{editor.MajorMinor}: {tests.Failed} of {TestRun.CountTests(tests.Total)} failed. Its results: " +
                    resultsPath);
                WriteTestFailures(config, sandbox, tests.Failures);
            }
            else if (exitCode != 0)
            {
                result = SandboxResult.Failed;
                WriteEditorFailure(editor, exitCode, logPath);
            }
            else if (runTests && tests is null)
            {
                result = SandboxResult.Failed;
                Console.Error.WriteLine($"{editor.MajorMinor}: the editor wrote no test results. Its log: {logPath}");
            }

            List<CompilerMessage> toolFailures = messages.FindAll(message => !message.IsError);
            if (toolFailures.Count > 0)
            {
                Console.Error.WriteLine(
                    $"{editor.MajorMinor}: warning: a source generator or analyzer failed, so code it provides may be " +
                    "missing:");
                WriteMessages(config, sandbox, toolFailures);
            }

            if (result == SandboxResult.Ready)
                Console.WriteLine($"{editor.MajorMinor}: ready, in {stopwatch.Elapsed.TotalSeconds:F0} seconds");
            return new(result, assetsWithoutMeta, ToolFailed: toolFailures.Count > 0, tests);

            static void WriteMessages(ResolvedConfig config, string sandbox, List<CompilerMessage> messages)
            {
                const int MaxListed = 20;
                foreach (CompilerMessage message in messages.Take(MaxListed))
                {
                    string path = message.FilePath is null
                        ? ""
                        : CommandHelpers.GetDisplayPath(
                            PackageSnapshot.GetSourcePath(sandbox, config.Packages, message.FilePath));
                    Console.Error.WriteLine($"    {path}{message.TextAfterPath}");
                }

                if (messages.Count > MaxListed) Console.Error.WriteLine($"    and {messages.Count - MaxListed} more");
            }

            static void WriteTestFailures(ResolvedConfig config, string sandbox, List<TestFailure> failures)
            {
                const int MaxListed = 20;
                const int MaxMessageLines = 10;
                foreach (TestFailure failure in failures.Take(MaxListed))
                {
                    string location = failure.FilePath is null
                        ? ""
                        : CommandHelpers.GetDisplayPath(
                            PackageSnapshot.GetSourcePath(sandbox, config.Packages, failure.FilePath)) +
                            $"({failure.Line}): ";
                    Console.Error.WriteLine($"    {location}{failure.Name}");
                    foreach (string line in failure.Message.Take(MaxMessageLines))
                        Console.Error.WriteLine(line.Length == 0 ? "" : $"        {line}");
                    if (failure.Message.Count > MaxMessageLines)
                        Console.Error.WriteLine($"        and {failure.Message.Count - MaxMessageLines} more lines");
                }

                if (failures.Count > MaxListed) Console.Error.WriteLine($"    and {failures.Count - MaxListed} more");
            }
        }

        public static bool Prepare(
            ResolvedConfig config, ConfiguredEditor editor, bool live, string commandName, out int assetsWithoutMeta)
        {
            assetsWithoutMeta = 0;
            EditorInstall install = GetInstall(editor);
            string sandbox = editor.SandboxFolder;
            string displayFolder = CommandHelpers.GetDisplayPath(sandbox);

            if (File.Exists(Path.Combine(sandbox, "ProjectSettings", "ProjectVersion.txt")))
                Console.WriteLine($"{editor.MajorMinor}: {displayFolder} exists; refreshing it with {install.Version}");
            else
            {
                if (Directory.Exists(sandbox) && Directory.EnumerateFileSystemEntries(sandbox).Any())
                {
                    Console.Error.WriteLine(
                        $"{editor.MajorMinor}: {displayFolder} exists but isn't a Unity project. Delete it, then try again.");
                    return false;
                }

                Console.WriteLine($"{editor.MajorMinor}: creating {displayFolder} with {install.Version}");
                string createLogPath = GetLogPath(sandbox, "unisandbox-create.log");
                int exitCode = RunEditor(editor, createLogPath, "-quit", "-createProject", sandbox);
                if (exitCode != 0)
                {
                    WriteEditorFailure(editor, exitCode, createLogPath);
                    return false;
                }
            }

            List<string> names = new();
            List<(string Name, string Version)> dependencies = new();
            foreach (ConfiguredPackage package in config.Packages)
            {
                string name = package.Name
                    ?? throw new InvalidOperationException($"The package in {package.Folder} has no name.");
                names.Add(name);
                if (live)
                {
                    dependencies.Add((name, SandboxManifest.GetLiveReference(sandbox, package.Folder)));
                    continue;
                }

                List<string> files = PackageSnapshot.FindFiles(package.Folder, config.SandboxRoot);
                List<string> missing = PackageSnapshot.FindAssetsWithoutMeta(files);
                assetsWithoutMeta += missing.Count;
                WriteAssetsWithoutMeta(editor.MajorMinor, name, missing, config, commandName);
                bool updated = PackageSnapshot.Write(package.Folder, files, PackageSnapshot.GetPath(sandbox, name));
                Console.WriteLine(updated
                    ? $"{editor.MajorMinor}: packed {name} ({files.Count} files)"
                    : $"{editor.MajorMinor}: {name} is unchanged since its last snapshot");
                dependencies.Add((name, PackageSnapshot.GetReference(name)));
            }

            if (!live)
            {
                foreach (string path in PackageSnapshot.DeleteOthers(sandbox, names))
                {
                    Console.WriteLine(
                        $"{editor.MajorMinor}: deleted {CommandHelpers.GetDisplayPath(path)}, because no configured " +
                        "package uses it");
                }
            }

            foreach (string idePackage in new[] { "com.unity.ide.visualstudio", "com.unity.ide.rider" })
            {
                string? version = BundledPackages.FindVersion(install.DataFolder, idePackage);
                if (version is null) Console.WriteLine($"{editor.MajorMinor}: {install.Version} doesn't bundle {idePackage}; leaving it out");
                else dependencies.Add((idePackage, version));
            }

            SandboxManifest.SetDependencies(SandboxManifest.GetPath(sandbox), dependencies, testables: names);
            return true;

            static void WriteAssetsWithoutMeta(
                UnityMajorMinor majorMinor,
                string packageName,
                List<string> assets,
                ResolvedConfig config,
                string commandName)
            {
                const int MaxListed = 10;
                if (assets.Count == 0) return;

                UnityMajorMinor primary = config.Editors.Find(candidate => candidate.IsPrimary)!.MajorMinor;
                Console.Error.WriteLine(
                    $"{majorMinor}: warning: this editor will ignore these files and folders in {packageName}, " +
                    "because they have no .meta file. Let the primary editor import them first: focus it if it's " +
                    $"open, or run {commandName} {primary}.");
                foreach (string asset in assets.Take(MaxListed)) Console.Error.WriteLine($"    {asset}");
                if (assets.Count > MaxListed) Console.Error.WriteLine($"    and {assets.Count - MaxListed} more");
            }
        }

        public static EditorInstall GetInstall(ConfiguredEditor editor) =>
            editor.Install ?? throw new InvalidOperationException($"No editor is installed for {editor.MajorMinor}.");

        private static int RunEditor(ConfiguredEditor editor, string logPath, params string[] arguments)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            return EditorProcess.RunBatchMode(GetInstall(editor), logPath, arguments);
        }

        private static void WriteEditorFailure(ConfiguredEditor editor, int exitCode, string logPath)
        {
            Console.Error.WriteLine($"{editor.MajorMinor}: the editor exited with code {exitCode}. Its log: {logPath}");
            foreach (string error in EditorLog.FindPackageErrors(logPath)) Console.Error.WriteLine($"    {error}");
        }
    }
}
