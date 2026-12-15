using System.Text.Json;
using System.Text.Json.Serialization;

namespace UniSandbox
{
    internal sealed partial record ConfigFile
    {
        public const string FileName = "unisandbox.json";
        public const string DefaultSandboxDir = "Sandboxes";

        public string? SandboxDir { get; init; }
        public required IReadOnlyList<string> Editors { get; init; }
        public required IReadOnlyList<string> Packages { get; init; }

        public static string? Find(string startFolder)
        {
            for (DirectoryInfo? folder = new(startFolder); folder is not null; folder = folder.Parent)
            {
                string path = Path.Combine(folder.FullName, FileName);
                if (File.Exists(path)) return path;
            }

            return null;
        }

        public static ConfigFile Load(string path)
        {
            using FileStream stream = File.OpenRead(path);
            return JsonSerializer.Deserialize(stream, JsonContext.Default.ConfigFile)
                ?? throw new JsonException("The config must be a JSON object.");
        }

        [JsonSourceGenerationOptions(
            PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            RespectNullableAnnotations = true)]
        [JsonSerializable(typeof(ConfigFile))]
        private sealed partial class JsonContext : JsonSerializerContext { }
    }
}
