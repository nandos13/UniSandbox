using System.Text.Json;
using System.Text.Json.Nodes;

namespace UniSandbox
{
    internal static class SandboxManifest
    {
        public static string GetPath(string sandboxFolder) => Path.Combine(sandboxFolder, "Packages", "manifest.json");

        public static string GetLiveReference(string sandboxFolder, string packageFolder) =>
            "file:" + Path.GetRelativePath(Path.Combine(sandboxFolder, "Packages"), packageFolder).Replace('\\', '/');

        public static void SetDependencies(string manifestPath, IEnumerable<(string Name, string Version)> dependencies)
        {
            JsonObject manifest = JsonNode.Parse(File.ReadAllText(manifestPath)) as JsonObject
                ?? throw new JsonException($"{manifestPath} isn't a JSON object.");
            if (manifest["dependencies"] is not JsonObject existing)
            {
                existing = new JsonObject();
                manifest["dependencies"] = existing;
            }

            foreach ((string name, string version) in dependencies) existing[name] = version;

            using FileStream stream = File.Create(manifestPath);
            using (Utf8JsonWriter writer = new(stream, new JsonWriterOptions { Indented = true }))
                manifest.WriteTo(writer);
            stream.WriteByte((byte)'\n');
        }
    }
}
