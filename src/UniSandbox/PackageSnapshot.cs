using System.Formats.Tar;
using System.IO.Compression;

namespace UniSandbox
{
    internal static class PackageSnapshot
    {
        private const string FolderName = "Snapshots";

        // Fixed, as npm does, so that touching a file without changing it leaves the snapshot unchanged.
        private static DateTimeOffset ModificationTime => new(1985, 10, 26, 8, 15, 0, TimeSpan.Zero);

        public static string GetPath(string sandboxFolder, string packageName) =>
            Path.Combine(sandboxFolder, FolderName, packageName + ".tgz");

        public static string GetReference(string packageName) => $"file:../{FolderName}/{packageName}.tgz";

        public static List<string> DeleteOthers(string sandboxFolder, IReadOnlyCollection<string> packageNames)
        {
            List<string> deleted = new();
            string folder = Path.Combine(sandboxFolder, FolderName);
            if (!Directory.Exists(folder)) return deleted;

            foreach (string path in Directory.GetFiles(folder))
            {
                if (packageNames.Any(name => path == GetPath(sandboxFolder, name))) continue;

                File.Delete(path);
                deleted.Add(path);
            }

            deleted.Sort(StringComparer.Ordinal);
            return deleted;
        }

        public static string GetSourcePath(
            string sandboxFolder, IEnumerable<ConfiguredPackage> packages, string pathInSandbox)
        {
            string path = Path.GetFullPath(pathInSandbox, sandboxFolder);
            string cacheFolder = Path.Combine(sandboxFolder, "Library", "PackageCache") + Path.DirectorySeparatorChar;
            if (!path.StartsWith(cacheFolder, StringComparison.Ordinal)) return path;

            // The editor unpacks a snapshot to Library/PackageCache/<name>@<suffix>/.
            string pathInCache = path[cacheFolder.Length..];
            int separator = pathInCache.IndexOf(Path.DirectorySeparatorChar);
            int at = pathInCache.IndexOf('@');
            if (separator < 0 || at < 0 || at > separator) return path;

            string name = pathInCache[..at];
            ConfiguredPackage? package = packages.FirstOrDefault(candidate => candidate.Name == name);
            return package is null ? path : Path.Combine(package.Folder, pathInCache[(separator + 1)..]);
        }

        public static List<string> FindFiles(string packageFolder, string excludedFolder)
        {
            List<string> files = new();
            AddFiles(packageFolder, "", excludedFolder, files);
            files.Sort(StringComparer.Ordinal);
            return files;

            static void AddFiles(string folder, string prefix, string excludedFolder, List<string> files)
            {
                foreach (string path in Directory.EnumerateFiles(folder))
                {
                    string name = Path.GetFileName(path);
                    if (!name.StartsWith('.')) files.Add(prefix + name);
                }

                foreach (string path in Directory.EnumerateDirectories(folder))
                {
                    string name = Path.GetFileName(path);
                    if (!name.StartsWith('.') && path != excludedFolder)
                        AddFiles(path, prefix + name + "/", excludedFolder, files);
                }
            }
        }

        public static List<string> FindAssetsWithoutMeta(IReadOnlyCollection<string> files)
        {
            HashSet<string> present = new(files, StringComparer.Ordinal);
            SortedSet<string> missing = new(StringComparer.Ordinal);
            foreach (string file in files)
            {
                string[] parts = file.Split('/');
                string name = parts[^1];
                if (name.EndsWith(".meta", StringComparison.Ordinal) || UnityAssetNames.IsIgnoredFile(name)) continue;
                if (parts[..^1].Any(UnityAssetNames.IsIgnoredFolder)) continue;

                for (int count = 1; count <= parts.Length; count++)
                {
                    string asset = string.Join('/', parts, 0, count);
                    if (!present.Contains(asset + ".meta")) missing.Add(asset);
                }
            }

            return missing.ToList();
        }

        public static bool Write(string packageFolder, IReadOnlyList<string> files, string snapshotPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(snapshotPath)!);
            string newPath = snapshotPath + ".new";
            using (FileStream output = File.Create(newPath))
            using (GZipStream gzip = new(output, CompressionLevel.Optimal))
            using (TarWriter writer = new(gzip, TarEntryFormat.Ustar))
            {
                foreach (string file in files) WriteEntry(writer, Path.Combine(packageFolder, file), "package/" + file);
            }

            if (File.Exists(snapshotPath) && HaveSameBytes(newPath, snapshotPath))
            {
                File.Delete(newPath);
                return false;
            }

            File.Move(newPath, snapshotPath, overwrite: true);
            return true;

            static void WriteEntry(TarWriter writer, string path, string entryName)
            {
                using FileStream data = File.OpenRead(path);
                UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead
                    | UnixFileMode.OtherRead;
                if (!OperatingSystem.IsWindows() && (File.GetUnixFileMode(path) & UnixFileMode.UserExecute) != 0)
                    mode |= UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

                // Pax only for a name too long for ustar. .NET names each Pax header after the process ID, so a
                // Pax entry differs on every run, and the editor would unpack and recompile an unchanged package.
                // A rejected ustar entry writes nothing and leaves the data unread.
                try
                {
                    writer.WriteEntry(Describe(new UstarTarEntry(TarEntryType.RegularFile, entryName), data, mode));
                }
                catch (ArgumentException)
                {
                    writer.WriteEntry(Describe(new PaxTarEntry(TarEntryType.RegularFile, entryName), data, mode));
                }
            }

            static TarEntry Describe(TarEntry entry, Stream data, UnixFileMode mode)
            {
                entry.ModificationTime = ModificationTime;
                entry.Mode = mode;
                entry.DataStream = data;
                return entry;
            }

            static bool HaveSameBytes(string path, string otherPath) =>
                new FileInfo(path).Length == new FileInfo(otherPath).Length
                && File.ReadAllBytes(path).AsSpan().SequenceEqual(File.ReadAllBytes(otherPath));
        }
    }
}
