using System.Text.Json;

namespace UniSandbox
{
    internal static class BundledPackages
    {
        public static string? FindVersion(string dataFolder, string packageName)
        {
            string manifestPath = Path.Combine(dataFolder, "Resources", "PackageManager", "Editor", "manifest.json");
            if (!File.Exists(manifestPath)) return null;

            using FileStream stream = File.OpenRead(manifestPath);
            using JsonDocument manifest = JsonDocument.Parse(stream);
            JsonElement root = manifest.RootElement;
            return root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("packages", out JsonElement packages)
                && packages.ValueKind == JsonValueKind.Object
                && packages.TryGetProperty(packageName, out JsonElement package)
                && package.ValueKind == JsonValueKind.Object
                && package.TryGetProperty("version", out JsonElement version)
                && version.ValueKind == JsonValueKind.String
                    ? version.GetString()
                    : null;
        }
    }
}
