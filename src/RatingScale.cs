using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace MosBondScreener
{
    internal static class RatingScale
    {
        private static readonly string[] Levels = new string[]
        {
            "AAA", "AA+", "AA", "AA-",
            "A+", "A", "A-",
            "BBB+", "BBB", "BBB-",
            "BB+", "BB", "BB-",
            "B+", "B", "B-",
            "CCC+", "CCC", "CCC-",
            "CC", "C", "D"
        };

        private static readonly Dictionary<string, int> Ranks = BuildRanks();

        public static readonly string[] GroupNames = new string[]
        {
            "\u0431\u0435\u0437", "CC/C", "CCC", "B", "BB", "BBB", "A", "AA", "AAA"
        };

        // Точная шкала фильтра: от низшего рейтинга к высшему.
        // "без" означает отсутствие рейтинга (ранг 0).
        public static readonly string[] FilterLevels = new string[]
        {
            "\u0431\u0435\u0437",
            "D", "C", "CC",
            "CCC-", "CCC", "CCC+",
            "B-", "B", "B+",
            "BB-", "BB", "BB+",
            "BBB-", "BBB", "BBB+",
            "A-", "A", "A+",
            "AA-", "AA", "AA+",
            "AAA"
        };

        public static string Normalize(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }

            string value = raw.Trim().ToUpperInvariant();
            if (value.Length == 0)
            {
                return string.Empty;
            }

            if (value.IndexOf("\u041e\u0422\u041e\u0417\u0412\u0410\u041d", StringComparison.Ordinal) >= 0 ||
                value == "NR" ||
                value == "\u041d\u0415\u0422" ||
                value == "-" ||
                value == "\u2014" ||
                value == "N/A")
            {
                return string.Empty;
            }

            value = Regex.Replace(value, @"[\(\[].*?[\)\]]", string.Empty);
            value = Regex.Replace(value, @"\|.*?\|", string.Empty);
            value = value.Replace(" ", string.Empty);

            Match match = Regex.Match(
                value,
                @"(AAA|AA\+|AA-|AA|A\+|A-|A|BBB\+|BBB-|BBB|BB\+|BB-|BB|B\+|B-|B|CCC\+|CCC-|CCC|CC|C|D)");
            if (!match.Success)
            {
                return string.Empty;
            }

            string rating = match.Value;
            return Ranks.ContainsKey(rating) ? rating : string.Empty;
        }

        public static string Group(string rating)
        {
            string value = Normalize(rating);
            if (value.Length == 0)
            {
                return string.Empty;
            }

            if (value.StartsWith("CCC", StringComparison.Ordinal))
            {
                return "CCC";
            }
            if (value.StartsWith("CC", StringComparison.Ordinal) ||
                value == "C" || value == "D")
            {
                return "CC/C";
            }
            return value.Substring(0, 1);
        }

        public static bool GroupBounds(string group, out int minRank, out int maxRank)
        {
            minRank = 0;
            maxRank = 0;

            if (string.Equals(group, "\u0431\u0435\u0437", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(group, "\u0431\u0435\u0437 \u0440\u0435\u0439\u0442\u0438\u043d\u0433\u0430", StringComparison.Ordinal) ||
                string.IsNullOrEmpty(group))
            {
                return true;
            }
            if (string.Equals(group, "CC/C", StringComparison.OrdinalIgnoreCase)) { minRank = 1; maxRank = 3; return true; }
            if (string.Equals(group, "CCC", StringComparison.OrdinalIgnoreCase)) { minRank = 4; maxRank = 6; return true; }
            if (string.Equals(group, "B", StringComparison.OrdinalIgnoreCase)) { minRank = 7; maxRank = 9; return true; }
            if (string.Equals(group, "BB", StringComparison.OrdinalIgnoreCase)) { minRank = 10; maxRank = 12; return true; }
            if (string.Equals(group, "BBB", StringComparison.OrdinalIgnoreCase)) { minRank = 13; maxRank = 15; return true; }
            if (string.Equals(group, "A", StringComparison.OrdinalIgnoreCase)) { minRank = 16; maxRank = 18; return true; }
            if (string.Equals(group, "AA", StringComparison.OrdinalIgnoreCase)) { minRank = 19; maxRank = 21; return true; }
            if (string.Equals(group, "AAA", StringComparison.OrdinalIgnoreCase)) { minRank = 22; maxRank = 22; return true; }
            return false;
        }

        public static int Rank(string rating)
        {
            if (string.IsNullOrEmpty(rating))
            {
                return 0;
            }

            int rank;
            return Ranks.TryGetValue(rating, out rank) ? rank : 0;
        }

        public static string Estimate(double zSpread, double yield)
        {
            if (zSpread > 0.0)
            {
                return FromSpread(zSpread);
            }
            if (yield > 0)
            {
                return FromYield(yield);
            }
            return string.Empty;
        }

        public static string FromSpread(double zSpread)
        {
            if (zSpread <= 0.0) return "AAA";
            if (zSpread <= 0.5) return "AA+";
            if (zSpread <= 1.0) return "AA";
            if (zSpread <= 1.5) return "AA-";
            if (zSpread <= 2.0) return "A+";
            if (zSpread <= 2.5) return "A";
            if (zSpread <= 3.0) return "A-";
            if (zSpread <= 3.5) return "BBB+";
            if (zSpread <= 4.0) return "BBB";
            if (zSpread <= 5.0) return "BBB-";
            if (zSpread <= 6.0) return "BB+";
            if (zSpread <= 7.5) return "BB";
            if (zSpread <= 9.0) return "BB-";
            if (zSpread <= 11.0) return "B+";
            if (zSpread <= 14.0) return "B";
            if (zSpread <= 18.0) return "B-";
            if (zSpread <= 24.0) return "CCC+";
            if (zSpread <= 30.0) return "CCC";
            if (zSpread <= 40.0) return "CCC-";
            if (zSpread <= 55.0) return "CC";
            return "C";
        }

        public static string FromYield(double yield)
        {
            if (yield <= 8.0) return "AAA";
            if (yield <= 9.0) return "AA+";
            if (yield <= 10.0) return "AA";
            if (yield <= 11.0) return "AA-";
            if (yield <= 12.0) return "A+";
            if (yield <= 13.0) return "A";
            if (yield <= 14.0) return "A-";
            if (yield <= 15.5) return "BBB+";
            if (yield <= 17.0) return "BBB";
            if (yield <= 19.0) return "BBB-";
            if (yield <= 21.0) return "BB+";
            if (yield <= 24.0) return "BB";
            if (yield <= 27.0) return "BB-";
            if (yield <= 30.0) return "B+";
            if (yield <= 34.0) return "B";
            if (yield <= 38.0) return "B-";
            if (yield <= 45.0) return "CCC+";
            if (yield <= 55.0) return "CCC";
            if (yield <= 65.0) return "CCC-";
            if (yield <= 80.0) return "CC";
            return "C";
        }

        private static Dictionary<string, int> BuildRanks()
        {
            Dictionary<string, int> result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Levels.Length; i++)
            {
                result[Levels[i]] = Levels.Length - i;
            }
            return result;
        }
    }
}
