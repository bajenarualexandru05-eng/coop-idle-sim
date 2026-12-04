using System;
using System.Globalization;
using System.Text;

namespace GoldenCoop.Core
{
    public enum NumberNotation
    {
        /// <summary>1.20K, 3.45M, 1.20B, 1.50T, then 1.00aa, 1.25ab ... 9.99zz, then scientific.</summary>
        Idle = 0,
        /// <summary>1.20e15</summary>
        Scientific = 1,
    }

    /// <summary>
    /// Human-friendly formatting for idle numbers. Always uses invariant culture so that
    /// "1.20K" never becomes "1,20K" on a device with a European locale.
    /// </summary>
    public static class BigDoubleFormatter
    {
        public static NumberNotation Notation = NumberNotation.Idle;

        private static readonly string[] NamedSuffixes = { "", "K", "M", "B", "T" };

        // Highest tier with a letter suffix: T is tier 4 (1e12); aa is tier 5 (1e15); zz is tier 5 + 675.
        private const int FirstLetterTier = 5;
        private const int LetterTierCount = 26 * 26;

        public static string Format(BigDouble value, int decimals = 2)
        {
            if (value.IsNaN) return "NaN";
            if (value.IsNegative) return "-" + Format(value.Abs(), decimals);
            if (value.IsZero) return "0";

            // Small numbers: show whole numbers plainly, fractions with up to 2 decimals.
            if (value.Exponent < 3)
            {
                double d = value.ToDouble();
                if (d < 0.01) return "0";
                if (d >= 100d || Math.Abs(d - Math.Round(d)) < 1e-9)
                    return Math.Floor(d).ToString("0", CultureInfo.InvariantCulture);
                return d.ToString("0.##", CultureInfo.InvariantCulture);
            }

            long tier = value.Exponent / 3;
            bool scientific = Notation == NumberNotation.Scientific || tier >= FirstLetterTier + LetterTierCount;
            if (scientific) return FormatScientific(value, decimals);

            // Mantissa shifted into the [1, 1000) range of this tier.
            double shifted = value.Mantissa * Math.Pow(10d, value.Exponent - tier * 3);
            // Truncate (not round) so 999.999K never renders as "1000.00K".
            double factor = Math.Pow(10d, decimals);
            shifted = Math.Floor(shifted * factor + 1e-9) / factor;

            return shifted.ToString("F" + decimals, CultureInfo.InvariantCulture) + GetSuffix((int)tier);
        }

        public static string FormatScientific(BigDouble value, int decimals = 2)
        {
            if (value.IsZero) return "0";
            double factor = Math.Pow(10d, decimals);
            double m = Math.Floor(value.Mantissa * factor + 1e-9) / factor;
            return m.ToString("F" + decimals, CultureInfo.InvariantCulture) + "e" + value.Exponent.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Tier 0 = "", 1 = K, 2 = M, 3 = B, 4 = T, 5 = aa, 6 = ab, ... 30 = az, 31 = ba ...</summary>
        public static string GetSuffix(int tier)
        {
            if (tier < NamedSuffixes.Length) return NamedSuffixes[tier];
            int index = tier - FirstLetterTier;
            var sb = new StringBuilder(2);
            sb.Append((char)('a' + index / 26 % 26));
            sb.Append((char)('a' + index % 26));
            return sb.ToString();
        }

        /// <summary>Currency text, e.g. "$1.20M".</summary>
        public static string Cash(BigDouble value) => "$" + Format(value);

        /// <summary>Rate text, e.g. "$3.45K/s".</summary>
        public static string PerSecond(BigDouble value) => Format(value) + "/s";

        public static string Percent(double fraction, int decimals = 0)
            => (fraction * 100d).ToString("F" + decimals, CultureInfo.InvariantCulture) + "%";

        public static string Multiplier(BigDouble value) => "x" + Format(value);

        /// <summary>Compact duration: "45s", "12m 05s", "3h 20m", "2d 4h".</summary>
        public static string Duration(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds)) return "--";
            if (seconds < 0) seconds = 0;
            var t = TimeSpan.FromSeconds(Math.Min(seconds, TimeSpan.MaxValue.TotalSeconds - 1));
            if (t.TotalDays >= 1) return $"{(int)t.TotalDays}d {t.Hours}h";
            if (t.TotalHours >= 1) return $"{(int)t.TotalHours}h {t.Minutes:00}m";
            if (t.TotalMinutes >= 1) return $"{(int)t.TotalMinutes}m {t.Seconds:00}s";
            return $"{Math.Ceiling(t.TotalSeconds)}s";
        }
    }
}
