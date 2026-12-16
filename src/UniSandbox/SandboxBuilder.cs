using System.Diagnostics;

namespace UniSandbox
{
    internal static class SandboxBuilder
    {
        public static bool CreatePrimary(ResolvedConfig config, ConfiguredEditor editor)
        {
            EditorInstall install = editor.Install
                ?? throw new InvalidOperationException($"No editor is installed for {editor.Line}.");
            string sandbox = editor.SandboxFolder;
            string displayFolder = Path.GetRelativePath(config.Folder, sandbox);
            string logsFolder = Path.Combine(sandbox, "Logs");
            Stopwatch stopwatch = Stopwatch.StartNew();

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
                Directory.CreateDirectory(logsFolder);
                if (!RunEditor(editor.Line, install, Path.Combine(logsFolder, "unisandbox-create.log"), "-createProject", sandbox))
                    return false;
            }

            List<(string Name, string Version)> dependencies = new();
            foreach (ConfiguredPackage package in config.Packages)
            {
                string name = package.Name
                    ?? throw new InvalidOperationException($"The package in {package.Folder} has no name.");
                dependencies.Add((name, SandboxManifest.GetLiveReference(sandbox, package.Folder)));
            }

            foreach (string idePackage in new[] { "com.unity.ide.visualstudio", "com.unity.ide.rider" })
            {
                string? version = BundledPackages.FindVersion(install.DataFolder, idePackage);
                if (version is null) Console.WriteLine($"{editor.Line}: {install.Version} doesn't bundle {idePackage}; leaving it out");
                else dependencies.Add((idePackage, version));
            }

            SandboxManifest.SetDependencies(SandboxManifest.GetPath(sandbox), dependencies);

            Console.WriteLine($"{editor.Line}: importing packages");
            Directory.CreateDirectory(logsFolder);
            if (!RunEditor(editor.Line, install, Path.Combine(logsFolder, "unisandbox-import.log"), "-projectPath", sandbox))
                return false;

            Console.WriteLine($"{editor.Line}: ready, in {stopwatch.Elapsed.TotalSeconds:F0} seconds");
            return true;
        }

        private static bool RunEditor(UnityVersionLine line, EditorInstall install, string logPath, params string[] arguments)
        {
            int exitCode = EditorProcess.RunBatchMode(install, logPath, arguments);
            if (exitCode == 0) return true;

            Console.Error.WriteLine($"{line}: the editor exited with code {exitCode}. Its log: {logPath}");
            foreach (string error in EditorLog.FindPackageErrors(logPath)) Console.Error.WriteLine($"    {error}");
            return false;
        }
    }
}
