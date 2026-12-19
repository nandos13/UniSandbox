using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace UniSandbox
{
    internal sealed partial record ConfigFile
    {
        public const string FileName = "unisandbox.json";
        public const string DefaultSandboxDir = "Sandboxes";
        public const bool DefaultRunTests = true;
        private const string NotAnObject = "The config must be a JSON object.";

        public string? SandboxDir { get; init; }
        public required IReadOnlyList<string> Editors { get; init; }
        public required IReadOnlyList<string> Packages { get; init; }
        public bool? RunTests { get; init; }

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
            ConfigFile? config;
            try
            {
                config = JsonSerializer.Deserialize(stream, JsonContext.Default.ConfigFile);
            }
            catch (JsonException exception)
            {
                throw new JsonException(
                    Describe(exception), exception.Path, exception.LineNumber, exception.BytePositionInLine, exception);
            }

            return config ?? throw new JsonException(NotAnObject);

            // System.Text.Json's messages name .NET types and members, and end with a 0-based location.
            static string Describe(JsonException exception)
            {
                string message = exception.Message;
                int locationStart = message.LastIndexOf(" Path: ", StringComparison.Ordinal);
                if (locationStart >= 0) message = message[..locationStart];

                Match unknownKey = UnknownKeyPattern().Match(message);
                if (unknownKey.Success) return $"Unknown key \"{unknownKey.Groups[1].Value}\".";

                Match missingKeys = MissingKeysPattern().Match(message);
                if (missingKeys.Success)
                {
                    string[] keys = QuotedNamePattern()
                        .Matches(missingKeys.Groups[1].Value)
                        .Select(match => $"\"{match.Groups[1].Value}\"")
                        .ToArray();
                    return keys.Length == 1
                        ? $"{keys[0]} is missing."
                        : $"{string.Join(", ", keys[..^1])} and {keys[^1]} are missing.";
                }

                string key = KeyPathPattern().Match(exception.Path ?? "").Groups[1].Value;
                if (message.Contains("could not be converted to", StringComparison.Ordinal))
                {
                    if (exception.Path == "$") return NotAnObject;
                    if (key == "sandboxDir") return "\"sandboxDir\" must be a string.";
                    if (key == "runTests") return "\"runTests\" must be true or false.";
                    if (key is "editors" or "packages") return $"\"{key}\" must be a list of strings.";
                }

                if (message.Contains("null values", StringComparison.Ordinal) && key.Length > 0)
                    return $"\"{key}\" can't be null.";
                return message;
            }
        }

        [GeneratedRegex(@"\AThe JSON property '(.*)' could not be mapped to any \.NET member")]
        private static partial Regex UnknownKeyPattern();

        [GeneratedRegex(@"missing required properties including: (.*)\z")]
        private static partial Regex MissingKeysPattern();

        [GeneratedRegex(@"'([^']*)'")]
        private static partial Regex QuotedNamePattern();

        [GeneratedRegex(@"\A\$\.([A-Za-z]+)")]
        private static partial Regex KeyPathPattern();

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
