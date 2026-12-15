using System.Globalization;
using System.Text.RegularExpressions;

namespace UniSandbox
{
    internal readonly partial record struct UnityVersionLine(int Major, int Minor) : IComparable<UnityVersionLine>
    {
        public static bool TryParse(string? text, out UnityVersionLine line)
        {
            line = default;
            if (text is null) return false;

            Match match = LinePattern().Match(text);
            if (!match.Success) return false;

            line = new(ParseNumber(match.Groups[1]), ParseNumber(match.Groups[2]));
            return true;

            static int ParseNumber(Group group) => int.Parse(group.ValueSpan, CultureInfo.InvariantCulture);
        }

        public int CompareTo(UnityVersionLine other) => (Major, Minor).CompareTo((other.Major, other.Minor));

        public override string ToString() => $"{Major}.{Minor}";

        [GeneratedRegex(@"\A([0-9]{1,9})\.([0-9]{1,9})\z")]
        private static partial Regex LinePattern();
    }
}
