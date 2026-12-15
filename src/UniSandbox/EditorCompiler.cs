using System.Diagnostics;
using System.Runtime.Versioning;

namespace UniSandbox
{
    [SupportedOSPlatform("linux")]
    internal sealed record EditorCompiler(
        string CscPath, string? RoslynVersion, string? DotnetPath, string? RuntimeVersion)
    {
        public static EditorCompiler? Find(string dataFolder)
        {
            string? cscPath = FindCsc(dataFolder);
            if (cscPath is null) return null;

            string roslynAssembly = Path.Combine(Path.GetDirectoryName(cscPath)!, "Microsoft.CodeAnalysis.CSharp.dll");
            string? roslynVersion = File.Exists(roslynAssembly)
                ? StripVersionSuffix(FileVersionInfo.GetVersionInfo(roslynAssembly).ProductVersion)
                : null;

            string runtimeFolder = Path.Combine(dataFolder, "NetCoreRuntime");
            string dotnetPath = Path.Combine(runtimeFolder, "dotnet");
            string? runtimeVersionFolder = FindHighestVersionFolder(
                Path.Combine(runtimeFolder, "shared", "Microsoft.NETCore.App"));

            return new(
                cscPath,
                roslynVersion,
                File.Exists(dotnetPath) ? dotnetPath : null,
                Path.GetFileName(runtimeVersionFolder));

            static string? FindCsc(string dataFolder)
            {
                string legacyCsc = Path.Combine(dataFolder, "DotNetSdkRoslyn", "csc.dll");
                if (File.Exists(legacyCsc)) return legacyCsc;

                string? sdkFolder = FindHighestVersionFolder(Path.Combine(dataFolder, "DotNetSdk", "sdk"));
                if (sdkFolder is null) return null;

                string sdkCsc = Path.Combine(sdkFolder, "Roslyn", "bincore", "csc.dll");
                return File.Exists(sdkCsc) ? sdkCsc : null;
            }
        }

        public static string? StripVersionSuffix(string? informationalVersion)
        {
            if (string.IsNullOrEmpty(informationalVersion)) return null;

            int suffixStart = informationalVersion.IndexOfAny(new[] { '-', '+' });
            return suffixStart < 0 ? informationalVersion : informationalVersion[..suffixStart];
        }

        private static string? FindHighestVersionFolder(string parent)
        {
            if (!Directory.Exists(parent)) return null;

            string? highestFolder = null;
            Version? highestVersion = null;
            foreach (string folder in Directory.EnumerateDirectories(parent))
            {
                if (!Version.TryParse(Path.GetFileName(folder), out Version? version)) continue;
                if (highestVersion is not null && version <= highestVersion) continue;

                highestFolder = folder;
                highestVersion = version;
            }

            return highestFolder;
        }
    }
}
