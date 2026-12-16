using System.Text.Json;

namespace UniSandbox
{
    internal sealed record ResolvedConfig(
        string Folder,
        string SandboxRoot,
        List<ConfiguredEditor> Editors,
        List<ConfiguredPackage> Packages,
        List<string> Problems)
    {
        public static ResolvedConfig Resolve(ConfigFile file, string folder, IReadOnlyList<EditorInstall> installs)
        {
            List<string> problems = new();
            string sandboxDir = file.SandboxDir ?? ConfigFile.DefaultSandboxDir;

            if (string.IsNullOrWhiteSpace(sandboxDir)) problems.Add("\"sandboxDir\" is empty.");
            if (file.Editors.Count == 0) problems.Add("\"editors\" is empty.");
            if (file.Packages.Count == 0) problems.Add("\"packages\" is empty.");

            List<(UnityVersionLine Line, EditorInstall? Install)> lines = new();
            foreach (string entry in file.Editors)
            {
                UnityVersionLine line;
                EditorInstall? install;
                if (UnityVersion.TryParse(entry, out UnityVersion version))
                {
                    line = version.Line;
                    install = installs.FirstOrDefault(candidate => candidate.Version == version);
                    if (install is null) problems.Add($"Editor {version} is not installed.");
                }
                else if (UnityVersionLine.TryParse(entry, out line))
                {
                    install = installs
                        .Where(candidate => candidate.Version.Line == line)
                        .MaxBy(candidate => candidate.Version);
                    if (install is null) problems.Add($"No {line} editor is installed.");
                }
                else
                {
                    problems.Add(
                        $"\"{entry}\" in \"editors\" is neither a version line, such as 6000.0, " +
                        "nor a version, such as 6000.0.85f2.");
                    continue;
                }

                if (lines.Exists(other => other.Line == line)) problems.Add($"\"editors\" lists {line} more than once.");
                lines.Add((line, install));
            }

            lines.Sort((a, b) => a.Line.CompareTo(b.Line));

            string sandboxRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(folder, sandboxDir)));

            List<ConfiguredEditor> editors = new();
            foreach ((UnityVersionLine line, EditorInstall? install) in lines)
            {
                string sandboxFolder = Path.GetFullPath(Path.Combine(sandboxRoot, line.ToString()));
                editors.Add(new(line, install, sandboxFolder, IsPrimary: editors.Count == 0));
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

            return new(folder, sandboxRoot, editors, packages, problems);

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
