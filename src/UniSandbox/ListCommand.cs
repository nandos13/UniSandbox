using System.CommandLine;

namespace UniSandbox
{
    internal static class ListCommand
    {
        public static Command Create()
        {
            Command command = new("list", "Lists the Unity editors installed through Unity Hub.");
            command.SetAction(Execute);
            return command;

            static int Execute(ParseResult parseResult)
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

                int versionWidth = installs.Max(install => install.Version.ToString().Length);
                foreach (EditorInstall install in installs)
                    Console.WriteLine($"{install.Version.ToString().PadRight(versionWidth)}  {install.Folder}");
                return 0;
            }
        }
    }
}
