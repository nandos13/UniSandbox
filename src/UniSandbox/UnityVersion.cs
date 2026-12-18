using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace UniSandbox
{
    internal readonly partial record struct UnityVersion(
        int Major, int Minor, int Patch, UnityReleaseType ReleaseType, int Revision)
        : IComparable<UnityVersion>
    {
        public UnityMajorMinor MajorMinor => new(Major, Minor);

        public static bool TryParse(string? text, out UnityVersion version)
        {
            version = default;
            if (text is null) return false;

            Match match = VersionPattern().Match(text);
            if (!match.Success) return false;

            UnityReleaseType releaseType = match.Groups[4].ValueSpan[0] switch
            {
                'a' => UnityReleaseType.Alpha,
                'b' => UnityReleaseType.Beta,
                'f' => UnityReleaseType.Final,
                'p' => UnityReleaseType.Patch,
                _ => throw new UnreachableException(),
            };
            version = new(
                ParseNumber(match.Groups[1]),
                ParseNumber(match.Groups[2]),
                ParseNumber(match.Groups[3]),
                releaseType,
                ParseNumber(match.Groups[5]));
            return true;

            static int ParseNumber(Group group) => int.Parse(group.ValueSpan, CultureInfo.InvariantCulture);
        }

        public int CompareTo(UnityVersion other) =>
            (Major, Minor, Patch, ReleaseType, Revision).CompareTo(
                (other.Major, other.Minor, other.Patch, other.ReleaseType, other.Revision));

        public override string ToString()
        {
            char releaseLetter = ReleaseType switch
            {
                UnityReleaseType.Alpha => 'a',
                UnityReleaseType.Beta => 'b',
                UnityReleaseType.Final => 'f',
                UnityReleaseType.Patch => 'p',
                _ => throw new UnreachableException(),
            };
            return $"{Major}.{Minor}.{Patch}{releaseLetter}{Revision}";
        }

        [GeneratedRegex(@"\A([0-9]{1,9})\.([0-9]{1,9})\.([0-9]{1,9})([abfp])([0-9]{1,9})\z")]
        private static partial Regex VersionPattern();
    }
}
