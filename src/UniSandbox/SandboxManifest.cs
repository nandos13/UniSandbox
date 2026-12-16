using System.Text.Json;
using System.Text.Json.Nodes;

namespace UniSandbox
{
    internal static class SandboxManifest
    {
        public static string GetPath(string sandboxFolder) => Path.Combine(sandboxFolder, "Packages", "manifest.json");

        public static string GetLiveReference(string sandboxFolder, string packageFolder) =>
            "file:" + Path.GetRelativePath(Path.Combine(sandboxFolder, "Packages"), packageFolder).Replace('\\', '/');

        public static bool UsesLiveFolders(string manifestPath)
        {
            if (!File.Exists(manifestPath)) return false;

            try
            {
                JsonObject? manifest = JsonNode.Parse(File.ReadAllText(manifestPath)) as JsonObject;
                if (manifest?["dependencies"] is not JsonObject dependencies) return false;

                return dependencies.Any(entry =>
                    IsLocal(entry.Value) && !entry.Value!.GetValue<string>().EndsWith(".tgz", StringComparison.Ordinal));
            }
            catch (JsonException)
            {
                return false;
            }
        }

        public static void SetDependencies(
            string manifestPath, IEnumerable<(string Name, string Version)> dependencies, IEnumerable<string> testables)
        {
            JsonObject manifest = JsonNode.Parse(File.ReadAllText(manifestPath)) as JsonObject
                ?? throw new JsonException($"{manifestPath} isn't a JSON object.");
            if (manifest["dependencies"] is not JsonObject existing)
            {
                existing = new JsonObject();
                manifest["dependencies"] = existing;
            }

            List<(string Name, string Version)> entries = dependencies.ToList();
            List<string> staleNames = existing
                .Where(entry => IsLocal(entry.Value) && !entries.Exists(dependency => dependency.Name == entry.Key))
                .Select(entry => entry.Key)
                .ToList();
            foreach (string name in staleNames) existing.Remove(name);
            foreach ((string name, string version) in entries) existing[name] = version;

            List<string> testableNames = new();
            if (manifest["testables"] is JsonArray existingTestables)
            {
                foreach (JsonNode? node in existingTestables)
                {
                    if (node is JsonValue value && value.TryGetValue(out string? name) && !staleNames.Contains(name))
                        testableNames.Add(name);
                }
            }

            foreach (string name in testables)
                if (!testableNames.Contains(name)) testableNames.Add(name);

            if (testableNames.Count == 0) manifest.Remove("testables");
            else manifest["testables"] = new JsonArray(testableNames.Select(name => (JsonNode?)name).ToArray());

            using FileStream stream = File.Create(manifestPath);
            using (Utf8JsonWriter writer = new(stream, new JsonWriterOptions { Indented = true }))
                manifest.WriteTo(writer);
            stream.WriteByte((byte)'\n');
        }

        private static bool IsLocal(JsonNode? version) =>
            version is JsonValue value
            && value.TryGetValue(out string? text)
            && text.StartsWith("file:", StringComparison.Ordinal);
    }
}
