namespace UniSandbox
{
    internal static class UnityAssetNames
    {
        public static bool IsIgnoredFolder(string name) => IsIgnored(name);

        public static bool IsIgnoredFile(string name) =>
            IsIgnored(name) || name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase);

        private static bool IsIgnored(string name) =>
            name.StartsWith('.') || name.EndsWith('~') || name.Equals("cvs", StringComparison.OrdinalIgnoreCase);
    }
}
