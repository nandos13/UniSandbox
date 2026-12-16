using System.Diagnostics;

namespace UniSandbox
{
    internal static class SandboxBuilder
    {
        public static string GetLogPath(string sandboxFolder, string fileName) =>
            Path.Combine(sandboxFolder, "Logs", fileName);

        public static bool Create(ResolvedConfig config, ConfiguredEditor editor)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            if (!Prepare(config, editor, live: editor.IsPrimary)) return false;

            Console.WriteLine($"{editor.Line}: importing packages");
            string sandbox = editor.SandboxFolder;
            if (!RunEditor(editor, GetLogPath(sandbox, "unisandbox-import.log"), "-projectPath", sandbox)) return false;

            Console.WriteLine($"{editor.Line}: ready, in {stopwatch.Elapsed.TotalSeconds:F0} seconds");
            return true;
        }

        public static bool Prepare(ResolvedConfig config, ConfiguredEditor editor, bool live)
        {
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
                if (!RunEditor(editor, GetLogPath(sandbox, "unisandbox-create.log"), "-createProject", sandbox))
                    return false;
            }

            List<(string Name, string Version)> dependencies = new();
            foreach (ConfiguredPackage package in config.Packages)
            {
                string name = package.Name
                    ?? throw new InvalidOperationException($"The package in {package.Folder} has no name.");
                if (live)
                {
                    dependencies.Add((name, SandboxManifest.GetLiveReference(sandbox, package.Folder)));
                    continue;
                }

                List<string> files = PackageSnapshot.FindFiles(package.Folder, config.SandboxRoot);
                WriteAssetsWithoutMeta(editor.Line, name, PackageSnapshot.FindAssetsWithoutMeta(files), config);
                bool updated = PackageSnapshot.Write(package.Folder, files, PackageSnapshot.GetPath(sandbox, name));
                Console.WriteLine(updated
                    ? $"{editor.Line}: packed {name} ({files.Count} files)"
                    : $"{editor.Line}: {name} is unchanged since its last snapshot");
                dependencies.Add((name, PackageSnapshot.GetReference(name)));
            }

            foreach (string idePackage in new[] { "com.unity.ide.visualstudio", "com.unity.ide.rider" })
            {
                string? version = BundledPackages.FindVersion(install.DataFolder, idePackage);
                if (version is null) Console.WriteLine($"{editor.Line}: {install.Version} doesn't bundle {idePackage}; leaving it out");
                else dependencies.Add((idePackage, version));
            }

            SandboxManifest.SetDependencies(SandboxManifest.GetPath(sandbox), dependencies);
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

        private static bool RunEditor(ConfiguredEditor editor, string logPath, params string[] arguments)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            int exitCode = EditorProcess.RunBatchMode(GetInstall(editor), logPath, arguments);
            if (exitCode == 0) return true;

            Console.Error.WriteLine($"{editor.Line}: the editor exited with code {exitCode}. Its log: {logPath}");
            foreach (string error in EditorLog.FindPackageErrors(logPath)) Console.Error.WriteLine($"    {error}");
            return false;
        }
    }
}
