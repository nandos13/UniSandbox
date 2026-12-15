using System.CommandLine;

namespace UniSandbox
{
    internal static class ListCommand
    {
        public static Command Create()
        {
            Option<bool> verboseOption = new("--verbose")
            {
                Description = "Also shows each editor's compiler and .NET host paths.",
            };
            Command command = new("list", "Lists the Unity editors installed through Unity Hub.");
            command.Options.Add(verboseOption);
            command.SetAction(parseResult => Execute(parseResult.GetValue(verboseOption)));
            return command;

            static int Execute(bool verbose)
            {
                if (!OperatingSystem.IsLinux())
                {
                    Console.Error.WriteLine("Finding Unity editors is only supported on Linux so far.");
                    return 1;
                }

                List<string> installRoots = EditorDiscovery.GetHubInstallRoots();
                List<EditorInstall> installs = EditorDiscovery.FindInstalls(installRoots);
                if (installs.Count == 0)
                {
                    Console.Error.WriteLine("No Unity editors found. Searched:");
                    foreach (string root in installRoots) Console.Error.WriteLine($"  {root}");
                    return 1;
                }

                string[] header = { "VERSION", "ROSLYN", ".NET", "FOLDER" };
                int[] widths = header.SkipLast(1).Select(cell => cell.Length).ToArray();
                List<(string[] Cells, EditorCompiler? Compiler)> rows = new();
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
                    rows.Add((cells, compiler));

                    for (int column = 0; column < widths.Length; column++)
                        widths[column] = Math.Max(widths[column], cells[column].Length);
                }

                WriteRow(header, widths);
                foreach ((string[] cells, EditorCompiler? compiler) in rows)
                {
                    WriteRow(cells, widths);
                    if (verbose) WriteCompilerPaths(compiler);
                }
                return 0;

                static void WriteRow(string[] cells, int[] widths) =>
                    Console.WriteLine(string.Join("  ", cells.Select(
                        (cell, column) => column < widths.Length ? cell.PadRight(widths[column]) : cell)));

                static void WriteCompilerPaths(EditorCompiler? compiler)
                {
                    if (compiler is null)
                    {
                        Console.WriteLine("    csc:    not found");
                        return;
                    }

                    Console.WriteLine($"    csc:    {compiler.CscPath}");
                    Console.WriteLine($"    dotnet: {compiler.DotnetPath ?? "not found"}");
                }
            }
        }
    }
}
