using System.Text.Json;

namespace UniSandbox
{
    internal sealed record ResolvedConfig(
        string Folder,
        string SandboxRoot,
        List<ConfiguredEditor> Editors,
        List<ConfiguredPackage> Packages,
        bool RunTests,
        List<string> Problems)
    {
        public static ResolvedConfig Resolve(ConfigFile file, string folder, IReadOnlyList<EditorInstall> installs)
        {
            List<string> problems = new();
            string sandboxDir = file.SandboxDir ?? ConfigFile.DefaultSandboxDir;

            if (string.IsNullOrWhiteSpace(sandboxDir)) problems.Add("\"sandboxDir\" is empty.");
            if (file.Editors.Count == 0) problems.Add("\"editors\" is empty.");
            if (file.Packages.Count == 0) problems.Add("\"packages\" is empty.");

            List<(UnityMajorMinor MajorMinor, EditorInstall? Install)> entries = new();
            foreach (string entry in file.Editors)
            {
                UnityMajorMinor majorMinor;
                EditorInstall? install;
                if (UnityVersion.TryParse(entry, out UnityVersion version))
                {
                    majorMinor = version.MajorMinor;
                    install = installs.FirstOrDefault(candidate => candidate.Version == version);
                    if (install is null) problems.Add($"Editor {version} is not installed.");
                }
                else if (UnityMajorMinor.TryParse(entry, out majorMinor))
                {
                    install = installs
                        .Where(candidate => candidate.Version.MajorMinor == majorMinor)
                        .MaxBy(candidate => candidate.Version);
                    if (install is null) problems.Add($"No {majorMinor} editor is installed.");
                }
                else
                {
                    problems.Add(
                        $"\"{entry}\" in \"editors\" is neither a major.minor version, such as 6000.0, " +
                        "nor an exact version, such as 6000.0.85f2.");
                    continue;
                }

                if (entries.Exists(other => other.MajorMinor == majorMinor))
                    problems.Add($"\"editors\" lists {majorMinor} more than once.");
                entries.Add((majorMinor, install));
            }

            entries.Sort((a, b) => a.MajorMinor.CompareTo(b.MajorMinor));

            string sandboxRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(folder, sandboxDir)));

            List<ConfiguredEditor> editors = new();
            foreach ((UnityMajorMinor majorMinor, EditorInstall? install) in entries)
            {
                string sandboxFolder = Path.GetFullPath(Path.Combine(sandboxRoot, majorMinor.ToString()));
                editors.Add(new(majorMinor, install, sandboxFolder, IsPrimary: editors.Count == 0));
            }

            List<ConfiguredPackage> packages = new();
            foreach (string entry in file.Packages)
            {
                if (string.IsNullOrWhiteSpace(entry))
                {
                    problems.Add("\"packages\" has an empty entry.");
                    continue;
                }

                string packageFolder = Path.GetFullPath(Path.Combine(folder, entry));
                string? name = ReadPackageName(entry, packageFolder, problems);
                if (name is not null && packages.Exists(other => other.Name == name))
                    problems.Add($"More than one package is named {name}.");
                if (!string.IsNullOrWhiteSpace(sandboxDir) && ImportsFolder(packageFolder, sandboxRoot))
                    problems.Add(
                        $"Package folder \"{entry}\" contains the sandbox folder \"{sandboxDir}\", so the editor would " +
                        "import the sandboxes as part of the package. Move the sandbox folder out of the package, or " +
                        "end its name with ~, such as \"Sandboxes~\", so the editor ignores it.");
                packages.Add(new(packageFolder, name));
            }

            return new(folder, sandboxRoot, editors, packages, file.RunTests ?? ConfigFile.DefaultRunTests, problems);

            static bool ImportsFolder(string packageFolder, string folder)
            {
                string relative = Path.GetRelativePath(packageFolder, folder);
                if (relative == ".") return true;
                bool outside = Path.IsPathRooted(relative)
                    || relative == ".."
                    || relative.StartsWith(".." + Path.DirectorySeparatorChar);
                if (outside) return false;

                return !relative.Split(Path.DirectorySeparatorChar).Any(UnityAssetNames.IsIgnoredFolder);
            }

            static string? ReadPackageName(string entry, string packageFolder, List<string> problems)
            {
                if (!Directory.Exists(packageFolder))
                {
                    problems.Add($"Package folder \"{entry}\" doesn't exist.");
                    return null;
                }

                string manifestPath = Path.Combine(packageFolder, "package.json");
                string manifestEntry = Path.Combine(entry, "package.json");
                if (!File.Exists(manifestPath))
                {
                    problems.Add($"\"{manifestEntry}\" doesn't exist.");
                    return null;
                }

                string? packageName;
                try
                {
                    using FileStream stream = File.OpenRead(manifestPath);
                    using JsonDocument manifest = JsonDocument.Parse(stream);
                    JsonElement root = manifest.RootElement;
                    packageName = root.ValueKind == JsonValueKind.Object
                        && root.TryGetProperty("name", out JsonElement nameElement)
                        && nameElement.ValueKind == JsonValueKind.String
                            ? nameElement.GetString()
                            : null;
                }
                catch (JsonException exception)
                {
                    problems.Add($"\"{manifestEntry}\": {exception.Message}");
                    return null;
                }

                if (!string.IsNullOrWhiteSpace(packageName)) return packageName;

                problems.Add($"\"{manifestEntry}\" has no \"name\".");
                return null;
            }
        }
    }
}
