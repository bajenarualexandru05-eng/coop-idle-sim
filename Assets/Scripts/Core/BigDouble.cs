using System;
using System.Globalization;
using UnityEngine;

namespace GoldenCoop.Core
{
    /// <summary>
    /// Arbitrary-magnitude number for idle economies: value = mantissa * 10^exponent.
    /// Invariant (normalized): mantissa == 0 (then exponent == 0) or 1 <= |mantissa| < 10.
    /// Range is ~1e(±9.2e18), so late-game values never overflow like double (1.8e308) would.
    /// Precision is that of a double (~15-17 significant digits), which is the norm for idle games.
    /// </summary>
    [Serializable]
    public struct BigDouble : IComparable<BigDouble>, IEquatable<BigDouble>, IFormattable
    {
        // Two numbers whose exponents differ by more than this are treated as "a + b == a".
        private const long MaxSignificantExponentGap = 17;

        [SerializeField] private double mantissa;
        [SerializeField] private long exponent;

        public double Mantissa => mantissa;
        public long Exponent => exponent;

        public static readonly BigDouble Zero = new BigDouble(0d, 0L, false);
        public static readonly BigDouble One = new BigDouble(1d, 0L, false);
        public static readonly BigDouble Ten = new BigDouble(1d, 1L, false);
        public static readonly BigDouble NaN = new BigDouble(double.NaN, 0L, false);

        // ------------------------------------------------------------------ construction

        public BigDouble(double mantissa, long exponent)
        {
            this.mantissa = mantissa;
            this.exponent = exponent;
            Normalize();
        }

        private BigDouble(double mantissa, long exponent, bool normalize)
        {
            this.mantissa = mantissa;
            this.exponent = exponent;
            if (normalize) Normalize();
        }

        public BigDouble(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                mantissa = double.NaN;
                exponent = 0;
                return;
            }
            if (value == 0d)
            {
                mantissa = 0d;
                exponent = 0;
                return;
            }
            exponent = (long)Math.Floor(Math.Log10(Math.Abs(value)));
            mantissa = value / Pow10(exponent);
            Normalize();
        }

        public static BigDouble FromMantissaExponent(double mantissa, long exponent) => new BigDouble(mantissa, exponent);

        private void Normalize()
        {
            if (double.IsNaN(mantissa) || double.IsInfinity(mantissa))
            {
                mantissa = double.NaN;
                exponent = 0;
                return;
            }
            if (mantissa == 0d)
            {
                exponent = 0;
                return;
            }
            double abs = Math.Abs(mantissa);
            if (abs >= 1d && abs < 10d) return;

            long shift = (long)Math.Floor(Math.Log10(abs));
            mantissa /= Pow10(shift);
            exponent += shift;

            // Guard against floating error at the boundaries (e.g. 9.99999999 -> 10).
            abs = Math.Abs(mantissa);
            if (abs >= 10d) { mantissa /= 10d; exponent++; }
            else if (abs < 1d) { mantissa *= 10d; exponent--; }
        }

        // Cached powers of ten for fast, accurate shifts within the double range.
        private static readonly double[] Pow10Cache = BuildPow10Cache();
        private const int Pow10CacheOffset = 323;

        private static double[] BuildPow10Cache()
        {
            var cache = new double[323 + 308 + 1];
            for (int i = 0; i < cache.Length; i++)
                cache[i] = double.Parse("1e" + (i - Pow10CacheOffset), CultureInfo.InvariantCulture);
            return cache;
        }

        private static double Pow10(long power)
        {
            long index = power + Pow10CacheOffset;
            if (index >= 0 && index < Pow10Cache.Length) return Pow10Cache[index];
            return Math.Pow(10d, power);
        }

        // ------------------------------------------------------------------ properties

        public bool IsZero => mantissa == 0d;
        public bool IsNaN => double.IsNaN(mantissa);
        public bool IsNegative => mantissa < 0d;
        public bool IsPositive => mantissa > 0d;
        public int Sign => Math.Sign(mantissa);

        /// <summary>Converts to double; returns +/-Infinity when out of double range.</summary>
        public double ToDouble()
        {
            if (IsNaN) return double.NaN;
            if (exponent > 308) return mantissa > 0 ? double.PositiveInfinity : double.NegativeInfinity;
            if (exponent < -324) return 0d;
            return mantissa * Pow10(exponent);
        }

        /// <summary>Clamped conversion for UI fill bars and small counts.</summary>
        public float ToFloatClamped() => (float)Math.Max(-3.4e38, Math.Min(3.4e38, ToDouble()));

        public long ToLongClamped()
        {
            double d = ToDouble();
            if (double.IsNaN(d)) return 0;
            if (d >= long.MaxValue) return long.MaxValue;
            if (d <= long.MinValue) return long.MinValue;
            return (long)d;
        }

        // ------------------------------------------------------------------ arithmetic

        public static BigDouble Add(BigDouble a, BigDouble b)
        {
            if (a.IsNaN || b.IsNaN) return NaN;
            if (a.IsZero) return b;
            if (b.IsZero) return a;

            // Align to the larger exponent.
            if (a.exponent < b.exponent) { var t = a; a = b; b = t; }
            long gap = a.exponent - b.exponent;
            if (gap > MaxSignificantExponentGap) return a;

            double m = a.mantissa + b.mantissa / Pow10(gap);
            return new BigDouble(m, a.exponent);
        }

        public static BigDouble Subtract(BigDouble a, BigDouble b) => Add(a, b.Negate());

        public static BigDouble Multiply(BigDouble a, BigDouble b)
        {
            if (a.IsNaN || b.IsNaN) return NaN;
            if (a.IsZero || b.IsZero) return Zero;
            return new BigDouble(a.mantissa * b.mantissa, a.exponent + b.exponent);
        }

        public static BigDouble Divide(BigDouble a, BigDouble b)
        {
            if (a.IsNaN || b.IsNaN || b.IsZero) return NaN;
            if (a.IsZero) return Zero;
            return new BigDouble(a.mantissa / b.mantissa, a.exponent - b.exponent);
        }

        public BigDouble Negate() => new BigDouble(-mantissa, exponent, false);
        public BigDouble Abs() => new BigDouble(Math.Abs(mantissa), exponent, false);

        public static BigDouble operator +(BigDouble a, BigDouble b) => Add(a, b);
        public static BigDouble operator -(BigDouble a, BigDouble b) => Subtract(a, b);
        public static BigDouble operator *(BigDouble a, BigDouble b) => Multiply(a, b);
        public static BigDouble operator /(BigDouble a, BigDouble b) => Divide(a, b);
        public static BigDouble operator -(BigDouble a) => a.Negate();

        public static BigDouble operator +(BigDouble a, double b) => Add(a, new BigDouble(b));
        public static BigDouble operator -(BigDouble a, double b) => Subtract(a, new BigDouble(b));
        public static BigDouble operator *(BigDouble a, double b) => Multiply(a, new BigDouble(b));
        public static BigDouble operator /(BigDouble a, double b) => Divide(a, new BigDouble(b));
        public static BigDouble operator *(double a, BigDouble b) => Multiply(new BigDouble(a), b);

        public static implicit operator BigDouble(double value) => new BigDouble(value);
        public static implicit operator BigDouble(long value) => new BigDouble(value);
        public static implicit operator BigDouble(int value) => new BigDouble(value);
        public static explicit operator double(BigDouble value) => value.ToDouble();

        // ------------------------------------------------------------------ math helpers

        /// <summary>log10 of the value as a double (exact enough for any idle-game exponent).</summary>
        public double Log10()
        {
            if (mantissa <= 0d) return double.NaN;
            return exponent + Math.Log10(mantissa);
        }

        public static double Log10(BigDouble value) => value.Log10();

        public double Ln() => Log10() * 2.302585092994046;

        /// <summary>Raises to a real power. Negative bases only support integer powers.</summary>
        public static BigDouble Pow(BigDouble value, double power)
        {
            if (value.IsNaN || double.IsNaN(power)) return NaN;
            if (power == 0d) return One;
            if (value.IsZero) return power > 0 ? Zero : NaN;

            bool negativeResult = false;
            if (value.IsNegative)
            {
                if (Math.Abs(power % 1d) > 0d) return NaN;
                negativeResult = Math.Abs(power % 2d) == 1d;
                value = value.Abs();
            }

            BigDouble result;
            // Fast, exact path when everything fits in a double (keeps sqrt(4) == 2 exactly).
            if (Math.Abs(value.exponent) < 300)
            {
                double direct = Math.Pow(value.ToDouble(), power);
                if (!double.IsInfinity(direct) && direct != 0d && !double.IsNaN(direct))
                {
                    result = new BigDouble(direct);
                    return negativeResult ? result.Negate() : result;
                }
            }

            // Large path: m^p * 10^(e*p), splitting e*p into whole + fraction to keep precision.
            double exponentProduct = value.exponent * power;
            double whole = Math.Floor(exponentProduct);
            if (Math.Abs(whole) > 9.0e18) return NaN; // exponent would overflow long
            double m = Math.Pow(value.mantissa, power) * Math.Pow(10d, exponentProduct - whole);
            result = new BigDouble(m, (long)whole);
            return negativeResult ? result.Negate() : result;
        }

        public BigDouble Pow(double power) => Pow(this, power);

        /// <summary>10^power for real powers (used for cost curves expressed in log space).</summary>
        public static BigDouble Pow10Big(double power)
        {
            double whole = Math.Floor(power);
            return new BigDouble(Math.Pow(10d, power - whole), (long)whole);
        }

        public static BigDouble Sqrt(BigDouble value) => Pow(value, 0.5d);

        public static BigDouble Floor(BigDouble value)
        {
            if (value.IsNaN) return NaN;
            if (value.exponent >= MaxSignificantExponentGap) return value; // no fractional part representable
            if (value.exponent < 0) return value.IsNegative ? -One : Zero;
            return new BigDouble(Math.Floor(value.ToDouble()));
        }

        /// <summary>
        /// Floor that forgives tiny floating error just below an integer (1.9999999999999996 -> 2).
        /// Use when converting formula results into whole currency amounts.
        /// </summary>
        public static BigDouble FloorTolerant(BigDouble value) => Floor(value * (1d + 1e-12));

        public static BigDouble Ceiling(BigDouble value)
        {
            if (value.IsNaN) return NaN;
            if (value.exponent >= MaxSignificantExponentGap) return value;
            if (value.exponent < 0) return value.IsPositive ? One : Zero;
            return new BigDouble(Math.Ceiling(value.ToDouble()));
        }

        public static BigDouble Round(BigDouble value)
        {
            if (value.IsNaN) return NaN;
            if (value.exponent >= MaxSignificantExponentGap) return value;
            return new BigDouble(Math.Round(value.ToDouble(), MidpointRounding.AwayFromZero));
        }

        public BigDouble Floor() => Floor(this);
        public BigDouble Ceiling() => Ceiling(this);
        public BigDouble Round() => Round(this);

        public static BigDouble Max(BigDouble a, BigDouble b) => a >= b ? a : b;
        public static BigDouble Min(BigDouble a, BigDouble b) => a <= b ? a : b;
        public static BigDouble Clamp(BigDouble v, BigDouble min, BigDouble max) => Max(min, Min(max, v));

        /// <summary>
        /// Sum of a geometric series: base * (r^owned) * (r^count - 1) / (r - 1).
        /// The standard "buy N" cost formula for idle games.
        /// </summary>
        public static BigDouble GeometricSeriesCost(BigDouble baseCost, double ratio, long owned, long count)
        {
            if (count <= 0) return Zero;
            if (Math.Abs(ratio - 1d) < 1e-12) return baseCost * count;
            var start = baseCost * Pow(ratio, owned);
            return start * (Pow(ratio, count) - One) / (ratio - 1d);
        }

        /// <summary>
        /// How many items can be afforded with <paramref name="budget"/> on a geometric cost curve.
        /// </summary>
        public static long MaxAffordable(BigDouble baseCost, double ratio, long owned, BigDouble budget)
        {
            if (budget.IsNegative || budget.IsZero) return 0;
            var start = baseCost * Pow(ratio, owned);
            if (budget < start) return 0;
            if (Math.Abs(ratio - 1d) < 1e-12) return (budget / start).Floor().ToLongClamped();
            // n = floor(log_r(budget*(r-1)/start + 1))
            double inner = (budget * (ratio - 1d) / start + One).Log10();
            long n = (long)Math.Floor(inner / Math.Log10(ratio));
            // Floating safety: verify and correct by one step.
            while (n > 0 && GeometricSeriesCost(baseCost, ratio, owned, n) > budget) n--;
            return Math.Max(0, n);
        }

        // ------------------------------------------------------------------ comparison

        public int CompareTo(BigDouble other)
        {
            if (IsNaN || other.IsNaN) return IsNaN.CompareTo(other.IsNaN);
            if (mantissa == other.mantissa && exponent == other.exponent) return 0;

            int signA = Sign, signB = other.Sign;
            if (signA != signB) return signA.CompareTo(signB);
            if (signA == 0) return 0;

            // Same sign, both non-zero.
            int expCompare = exponent.CompareTo(other.exponent);
            int magnitude = expCompare != 0 ? expCompare : Math.Abs(mantissa).CompareTo(Math.Abs(other.mantissa));
            return signA > 0 ? magnitude : -magnitude;
        }

        public bool Equals(BigDouble other) => CompareTo(other) == 0;
        public override bool Equals(object obj) => obj is BigDouble other && Equals(other);
        public override int GetHashCode() => unchecked(mantissa.GetHashCode() * 397) ^ exponent.GetHashCode();

        /// <summary>Equality with a relative tolerance (useful after many float operations).</summary>
        public bool ApproximatelyEquals(BigDouble other, double relativeTolerance = 1e-9)
        {
            if (IsZero && other.IsZero) return true;
            var diff = (this - other).Abs();
            var scale = Max(Abs(), other.Abs());
            return diff <= scale * relativeTolerance;
        }

        public static bool operator ==(BigDouble a, BigDouble b) => a.CompareTo(b) == 0;
        public static bool operator !=(BigDouble a, BigDouble b) => a.CompareTo(b) != 0;
        public static bool operator <(BigDouble a, BigDouble b) => a.CompareTo(b) < 0;
        public static bool operator >(BigDouble a, BigDouble b) => a.CompareTo(b) > 0;
        public static bool operator <=(BigDouble a, BigDouble b) => a.CompareTo(b) <= 0;
        public static bool operator >=(BigDouble a, BigDouble b) => a.CompareTo(b) >= 0;

        // ------------------------------------------------------------------ text

        /// <summary>
        /// Lossless round-trip format: "{mantissa:R}e{exponent}", e.g. "1.2345678901234567e42".
        /// Used by the save system so BigDouble never loses precision on disk.
        /// </summary>
        public string ToRoundTripString()
        {
            if (IsNaN) return "NaN";
            return mantissa.ToString("R", CultureInfo.InvariantCulture) + "e" + exponent.ToString(CultureInfo.InvariantCulture);
        }

        public static BigDouble Parse(string text)
        {
            if (!TryParse(text, out var value))
                throw new FormatException($"Invalid BigDouble: '{text}'");
            return value;
        }

        /// <summary>Parses "1.5e300", "12345", "-3.2E-5" and round-trip strings.</summary>
        public static bool TryParse(string text, out BigDouble value)
        {
            value = Zero;
            if (string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim();
            if (text == "NaN") { value = NaN; return true; }

            int eIndex = text.IndexOfAny(new[] { 'e', 'E' });
            if (eIndex < 0)
            {
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double plain)) return false;
                value = new BigDouble(plain);
                return true;
            }

            string mPart = text.Substring(0, eIndex);
            string ePart = text.Substring(eIndex + 1);
            if (!double.TryParse(mPart, NumberStyles.Float, CultureInfo.InvariantCulture, out double m)) return false;
            if (!long.TryParse(ePart, NumberStyles.Integer, CultureInfo.InvariantCulture, out long e)) return false;
            value = new BigDouble(m, e);
            return true;
        }

        public override string ToString() => BigDoubleFormatter.Format(this);

        public string ToString(string format, IFormatProvider formatProvider)
        {
            if (format == "R") return ToRoundTripString();
            return BigDoubleFormatter.Format(this);
        }
    }
}
