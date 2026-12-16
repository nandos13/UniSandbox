using System.Diagnostics;

namespace UniSandbox
{
    internal static class SandboxBuilder
    {
        public static string GetLogPath(string sandboxFolder, string fileName) =>
            Path.Combine(sandboxFolder, "Logs", fileName);

        public static SandboxResult Create(ResolvedConfig config, ConfiguredEditor editor, out int assetsWithoutMeta)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            if (!Prepare(config, editor, live: editor.IsPrimary, out assetsWithoutMeta)) return SandboxResult.Failed;

            Console.WriteLine($"{editor.Line}: importing packages");
            string sandbox = editor.SandboxFolder;
            string logPath = GetLogPath(sandbox, "unisandbox-import.log");
            int exitCode = RunEditor(editor, logPath, "-projectPath", sandbox);
            List<CompilerMessage> messages = EditorLog.FindCompilerMessages(logPath);

            SandboxResult result = SandboxResult.Ready;
            if (exitCode != 0 && EditorLog.HasCompileFailure(logPath))
            {
                result = SandboxResult.CompileErrors;
                Console.Error.WriteLine($"{editor.Line}: the code doesn't compile. Its log: {logPath}");
                WriteMessages(config, sandbox, messages.FindAll(message => message.IsError));
            }
            else if (exitCode != 0)
            {
                result = SandboxResult.Failed;
                WriteEditorFailure(editor, exitCode, logPath);
            }

            List<CompilerMessage> toolFailures = messages.FindAll(message => !message.IsError);
            if (toolFailures.Count > 0)
            {
                Console.Error.WriteLine(
                    $"{editor.Line}: warning: a source generator or analyzer failed, so code it provides may be " +
                    "missing:");
                WriteMessages(config, sandbox, toolFailures);
            }

            if (result == SandboxResult.Ready)
                Console.WriteLine($"{editor.Line}: ready, in {stopwatch.Elapsed.TotalSeconds:F0} seconds");
            return result;

            static void WriteMessages(ResolvedConfig config, string sandbox, List<CompilerMessage> messages)
            {
                const int MaxListed = 20;
                foreach (CompilerMessage message in messages.Take(MaxListed))
                {
                    string path = message.FilePath is null
                        ? ""
                        : Path.GetRelativePath(
                            config.Folder, PackageSnapshot.GetSourcePath(sandbox, config.Packages, message.FilePath));
                    Console.Error.WriteLine($"    {path}{message.TextAfterPath}");
                }

                if (messages.Count > MaxListed) Console.Error.WriteLine($"    and {messages.Count - MaxListed} more");
            }
        }

        public static bool Prepare(ResolvedConfig config, ConfiguredEditor editor, bool live, out int assetsWithoutMeta)
        {
            assetsWithoutMeta = 0;
            EditorInstall install = GetInstall(editor);
            string sandbox = editor.SandboxFolder;
            string displayFolder = Path.GetRelativePath(config.Folder, sandbox);

            if (File.Exists(Path.Combine(sandbox, "ProjectSettings", "ProjectVersion.txt")))
                Console.WriteLine($"{editor.Line}: {displayFolder} exists; refreshing it with {install.Version}");
            else
            {
                if (Directory.Exists(sandbox) && Directory.EnumerateFileSystemEntries(sandbox).Any())
                {
                    Console.Error.WriteLine(
                        $"{editor.Line}: {displayFolder} exists but isn't a Unity project. Delete it, then try again.");
                    return false;
                }

                Console.WriteLine($"{editor.Line}: creating {displayFolder} with {install.Version}");
                string createLogPath = GetLogPath(sandbox, "unisandbox-create.log");
                int exitCode = RunEditor(editor, createLogPath, "-createProject", sandbox);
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
                WriteAssetsWithoutMeta(editor.Line, name, missing, config);
                bool updated = PackageSnapshot.Write(package.Folder, files, PackageSnapshot.GetPath(sandbox, name));
                Console.WriteLine(updated
                    ? $"{editor.Line}: packed {name} ({files.Count} files)"
                    : $"{editor.Line}: {name} is unchanged since its last snapshot");
                dependencies.Add((name, PackageSnapshot.GetReference(name)));
            }

            if (!live)
            {
                foreach (string path in PackageSnapshot.DeleteOthers(sandbox, names))
                {
                    Console.WriteLine(
                        $"{editor.Line}: deleted {Path.GetRelativePath(config.Folder, path)}, because no configured " +
                        "package uses it");
                }
            }

            foreach (string idePackage in new[] { "com.unity.ide.visualstudio", "com.unity.ide.rider" })
            {
                string? version = BundledPackages.FindVersion(install.DataFolder, idePackage);
                if (version is null) Console.WriteLine($"{editor.Line}: {install.Version} doesn't bundle {idePackage}; leaving it out");
                else dependencies.Add((idePackage, version));
            }

            SandboxManifest.SetDependencies(SandboxManifest.GetPath(sandbox), dependencies, testables: names);
            return true;

            static void WriteAssetsWithoutMeta(
                UnityVersionLine line, string packageName, List<string> assets, ResolvedConfig config)
            {
                const int MaxListed = 10;
                if (assets.Count == 0) return;

                UnityVersionLine primaryLine = config.Editors.Find(candidate => candidate.IsPrimary)!.Line;
                Console.Error.WriteLine(
                    $"{line}: warning: this editor will ignore these files and folders in {packageName}, because " +
                    "they have no .meta file. Let the primary editor import them first: focus it if it's open, or " +
                    $"run create {primaryLine}.");
                foreach (string asset in assets.Take(MaxListed)) Console.Error.WriteLine($"    {asset}");
                if (assets.Count > MaxListed) Console.Error.WriteLine($"    and {assets.Count - MaxListed} more");
            }
        }

        public static EditorInstall GetInstall(ConfiguredEditor editor) =>
            editor.Install ?? throw new InvalidOperationException($"No editor is installed for {editor.Line}.");

        private static int RunEditor(ConfiguredEditor editor, string logPath, params string[] arguments)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            return EditorProcess.RunBatchMode(GetInstall(editor), logPath, arguments);
        }

        private static void WriteEditorFailure(ConfiguredEditor editor, int exitCode, string logPath)
        {
            Console.Error.WriteLine($"{editor.Line}: the editor exited with code {exitCode}. Its log: {logPath}");
            foreach (string error in EditorLog.FindPackageErrors(logPath)) Console.Error.WriteLine($"    {error}");
        }
    }
}
