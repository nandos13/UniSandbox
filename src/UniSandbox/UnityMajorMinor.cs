using System.Globalization;
using System.Text.RegularExpressions;

namespace UniSandbox
{
    internal readonly partial record struct UnityMajorMinor(int Major, int Minor) : IComparable<UnityMajorMinor>
    {
        public static bool TryParse(string? text, out UnityMajorMinor majorMinor)
        {
            majorMinor = default;
            if (text is null) return false;

            Match match = MajorMinorPattern().Match(text);
            if (!match.Success) return false;

            majorMinor = new(ParseNumber(match.Groups[1]), ParseNumber(match.Groups[2]));
            return true;

            static int ParseNumber(Group group) => int.Parse(group.ValueSpan, CultureInfo.InvariantCulture);
        }

        public int CompareTo(UnityMajorMinor other) => (Major, Minor).CompareTo((other.Major, other.Minor));

        public override string ToString() => $"{Major}.{Minor}";

        [GeneratedRegex(@"\A([0-9]{1,9})\.([0-9]{1,9})\z")]
        private static partial Regex MajorMinorPattern();
    }
}
