using System.Runtime.Versioning;
using System.Text.Json;

namespace UniSandbox
{
    [SupportedOSPlatform("linux")]
    internal static class EditorDiscovery
    {
        public static List<string> GetHubInstallRoots()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            List<string> roots = new() { Path.Combine(home, "Unity", "Hub", "Editor") };

            string configFolder = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string secondaryRootFile = Path.Combine(configFolder, "unityhub", "secondaryInstallPath.json");
            if (File.Exists(secondaryRootFile))
            {
                string? secondaryRoot = JsonSerializer.Deserialize<string>(File.ReadAllText(secondaryRootFile));
                if (!string.IsNullOrEmpty(secondaryRoot)) roots.Add(secondaryRoot);
            }

            return roots;
        }

        public static List<EditorInstall> FindInstalls(IEnumerable<string> installRoots)
        {
            List<EditorInstall> installs = new();
            foreach (string root in installRoots)
            {
                if (!Directory.Exists(root)) continue;

                foreach (string folder in Directory.EnumerateDirectories(root))
                {
                    if (!UnityVersion.TryParse(Path.GetFileName(folder), out UnityVersion version)) continue;
                    if (installs.Exists(install => install.Version == version)) continue;

                    string editorFolder = Path.Combine(folder, "Editor");
                    string executablePath = Path.Combine(editorFolder, "Unity");
                    if (File.Exists(executablePath))
                        installs.Add(new(version, folder, executablePath, Path.Combine(editorFolder, "Data")));
                }
            }

            installs.Sort((a, b) => a.Version.CompareTo(b.Version));
            return installs;
        }
    }
}
