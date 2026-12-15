using System.CommandLine;
using System.Runtime.Versioning;
using System.Text.Json;

namespace UniSandbox
{
    internal static class ListCommand
    {
        public static Command Create()
        {
            Option<bool> verboseOption = new("--verbose")
            {
                Description = "Also shows each editor's folder, compiler and .NET host paths.",
            };
            Option<FileInfo> configOption = new("--config")
            {
                HelpName = "path",
                Description = $"The config file to use. Without it, the nearest {ConfigFile.FileName} in the " +
                    "current folder or a parent folder is used.",
            };
            configOption.AcceptExistingOnly();
            Command command = new(
                "list",
                $"Lists the Unity editors and packages configured in {ConfigFile.FileName}. Without a config " +
                "file, lists the Unity editors installed through Unity Hub.");
            command.Options.Add(verboseOption);
            command.Options.Add(configOption);
            command.SetAction(parseResult => Execute(
                parseResult.GetValue(verboseOption), parseResult.GetValue(configOption)));
            return command;

            static int Execute(bool verbose, FileInfo? configFile)
            {
                if (!OperatingSystem.IsLinux())
                {
                    Console.Error.WriteLine("Finding Unity editors is only supported on Linux so far.");
                    return 1;
                }

                string? configPath = configFile?.FullName ?? ConfigFile.Find(Environment.CurrentDirectory);
                ConfigFile? config = null;
                if (configPath is not null)
                {
                    try
                    {
                        config = ConfigFile.Load(configPath);
                    }
                    catch (JsonException exception)
                    {
                        Console.Error.WriteLine($"{configPath}: {exception.Message}");
                        return 1;
                    }
                }

                List<string> installRoots = EditorDiscovery.GetHubInstallRoots();
                List<EditorInstall> installs = EditorDiscovery.FindInstalls(installRoots);
                if (installs.Count == 0)
                {
                    Console.Error.WriteLine("No Unity editors found. Searched:");
                    foreach (string root in installRoots) Console.Error.WriteLine($"  {root}");
                    return 1;
                }

                if (config is null)
                {
                    WriteInstalledEditors(installs, verbose);
                    return 0;
                }

                ResolvedConfig resolved = ResolvedConfig.Resolve(config, Path.GetDirectoryName(configPath)!, installs);
                Console.WriteLine($"Config: {configPath}");
                Console.WriteLine();
                WriteConfiguredEditors(resolved, verbose);
                Console.WriteLine();
                WritePackages(resolved);
                if (resolved.Problems.Count == 0) return 0;

                Console.Error.WriteLine();
                Console.Error.WriteLine("Problems:");
                foreach (string problem in resolved.Problems) Console.Error.WriteLine($"  {problem}");
                return 1;

                static void WriteInstalledEditors(List<EditorInstall> installs, bool verbose)
                {
                    List<(string[] Cells, string[] Details)> rows = new();
                    foreach (EditorInstall install in installs)
                    {
                        EditorCompiler? compiler = EditorCompiler.Find(install.DataFolder);
                        string[] cells =
                        {
                            install.Version.ToString(),
                            compiler?.RoslynVersion ?? "?",
                            compiler?.RuntimeVersion ?? "?",
                            install.Folder,
                        };
                        rows.Add((cells, verbose ? GetCompilerDetails(compiler) : Array.Empty<string>()));
                    }

                    WriteTable(new[] { "VERSION", "ROSLYN", ".NET", "FOLDER" }, rows);
                }

                static void WriteConfiguredEditors(ResolvedConfig config, bool verbose)
                {
                    List<(string[] Cells, string[] Details)> rows = new();
                    foreach (ConfiguredEditor editor in config.Editors)
                    {
                        EditorInstall? install = editor.Install;
                        EditorCompiler? compiler = install is null ? null : EditorCompiler.Find(install.DataFolder);
                        string[] cells =
                        {
                            editor.Line.ToString(),
                            install?.Version.ToString() ?? "?",
                            compiler?.RoslynVersion ?? "?",
                            compiler?.RuntimeVersion ?? "?",
                            Path.GetRelativePath(config.Folder, editor.SandboxFolder),
                            editor.IsPrimary ? "(primary)" : "",
                        };
                        string[] details = verbose && install is not null
                            ? GetCompilerDetails(compiler).Prepend($"folder: {install.Folder}").ToArray()
                            : Array.Empty<string>();
                        rows.Add((cells, details));
                    }

                    WriteTable(new[] { "LINE", "VERSION", "ROSLYN", ".NET", "SANDBOX", "" }, rows);
                }

                static void WritePackages(ResolvedConfig config)
                {
                    List<(string[] Cells, string[] Details)> rows = new();
                    foreach (ConfiguredPackage package in config.Packages)
                    {
                        string[] cells = { package.Name ?? "?", Path.GetRelativePath(config.Folder, package.Folder) };
                        rows.Add((cells, Array.Empty<string>()));
                    }

                    WriteTable(new[] { "PACKAGE", "FOLDER" }, rows);
                }
            }
        }

        [SupportedOSPlatform("linux")]
        private static string[] GetCompilerDetails(EditorCompiler? compiler) =>
            compiler is null
                ? new[] { "csc:    not found" }
                : new[] { $"csc:    {compiler.CscPath}", $"dotnet: {compiler.DotnetPath ?? "not found"}" };

        private static void WriteTable(string[] header, List<(string[] Cells, string[] Details)> rows)
        {
            int[] widths = header.Select(cell => cell.Length).ToArray();
            foreach ((string[] cells, _) in rows)
                for (int column = 0; column < widths.Length; column++)
                    widths[column] = Math.Max(widths[column], cells[column].Length);

            WriteRow(header, widths);
            foreach ((string[] cells, string[] details) in rows)
            {
                WriteRow(cells, widths);
                foreach (string detail in details) Console.WriteLine($"    {detail}");
            }

            static void WriteRow(string[] cells, int[] widths) =>
                Console.WriteLine(string.Join("  ", cells.Select((cell, column) => cell.PadRight(widths[column]))).TrimEnd());
        }
    }
}
