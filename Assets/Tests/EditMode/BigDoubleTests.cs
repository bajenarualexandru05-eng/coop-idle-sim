using GoldenCoop.Core;
using NUnit.Framework;

namespace GoldenCoop.Tests
{
    public class BigDoubleTests
    {
        [Test]
        public void Normalizes_Mantissa_Into_One_To_Ten()
        {
            var v = new BigDouble(12345d);
            Assert.That(v.Mantissa, Is.EqualTo(1.2345).Within(1e-12));
            Assert.That(v.Exponent, Is.EqualTo(4));
            Assert.That(new BigDouble(0.5d).Exponent, Is.EqualTo(-1));
            Assert.That(BigDouble.FromMantissaExponent(250, 10).Exponent, Is.EqualTo(12));
        }

        [Test]
        public void Arithmetic_Matches_Double_In_Range()
        {
            BigDouble a = 1234.5, b = 678.25;
            Assert.That((a + b).ToDouble(), Is.EqualTo(1912.75).Within(1e-9));
            Assert.That((a - b).ToDouble(), Is.EqualTo(556.25).Within(1e-9));
            Assert.That((a * b).ToDouble(), Is.EqualTo(1234.5 * 678.25).Within(1e-6));
            Assert.That((a / b).ToDouble(), Is.EqualTo(1234.5 / 678.25).Within(1e-12));
            Assert.That((a - a).IsZero, Is.True);
        }

        [Test]
        public void Handles_Values_Far_Beyond_Double_Range()
        {
            var huge = BigDouble.FromMantissaExponent(5, 400);
            var product = huge * huge;
            Assert.That(product.Exponent, Is.EqualTo(801));
            Assert.That(product.Mantissa, Is.EqualTo(2.5).Within(1e-12));
            Assert.That(double.IsInfinity(product.ToDouble()), Is.True);
            Assert.That((product / huge).ApproximatelyEquals(huge), Is.True);
        }

        [Test]
        public void Adding_Negligible_Values_Keeps_The_Larger()
        {
            var big = BigDouble.FromMantissaExponent(1, 100);
            Assert.That(big + 1d, Is.EqualTo(big));
        }

        [Test]
        public void Comparisons_Respect_Sign_And_Exponent()
        {
            Assert.That(new BigDouble(-5) < new BigDouble(3), Is.True);
            Assert.That(new BigDouble(-500) < new BigDouble(-5), Is.True);
            Assert.That(BigDouble.FromMantissaExponent(1, 50) > BigDouble.FromMantissaExponent(9.99, 49), Is.True);
            Assert.That(BigDouble.Zero < new BigDouble(1e-300), Is.True);
            Assert.That(new BigDouble(42) == new BigDouble(42d), Is.True);
        }

        [Test]
        public void Pow_Log_Sqrt()
        {
            Assert.That(BigDouble.Pow(2, 10).ToDouble(), Is.EqualTo(1024).Within(1e-9));
            Assert.That(BigDouble.Pow(10, 1000).Exponent, Is.EqualTo(1000));
            Assert.That(BigDouble.FromMantissaExponent(1, 500).Log10(), Is.EqualTo(500).Within(1e-12));
            Assert.That(BigDouble.Sqrt(BigDouble.FromMantissaExponent(4, 600)).ApproximatelyEquals(BigDouble.FromMantissaExponent(2, 300)), Is.True);
            Assert.That(BigDouble.Pow(-2, 3).ToDouble(), Is.EqualTo(-8).Within(1e-12));
            Assert.That(BigDouble.Pow(4, 0.5).ToDouble(), Is.EqualTo(2d), "sqrt must be exact for perfect squares");
            Assert.That(BigDouble.Pow(BigDouble.FromMantissaExponent(1.5, 2000), 2).ApproximatelyEquals(BigDouble.FromMantissaExponent(2.25, 4000)), Is.True);
        }

        [Test]
        public void Floor_Ceiling_Round()
        {
            Assert.That(new BigDouble(3.7).Floor().ToDouble(), Is.EqualTo(3));
            Assert.That(new BigDouble(3.2).Ceiling().ToDouble(), Is.EqualTo(4));
            Assert.That(new BigDouble(2.5).Round().ToDouble(), Is.EqualTo(3));
            Assert.That(new BigDouble(0.4).Floor().IsZero, Is.True);
            var huge = BigDouble.FromMantissaExponent(1.5, 40);
            Assert.That(huge.Floor(), Is.EqualTo(huge));
        }

        [TestCase(0d, 0L)]
        [TestCase(1.2345678901234567, 0L)]
        [TestCase(9.87654321, 12345L)]
        [TestCase(-3.3333333333333335, -77L)]
        [TestCase(1.0000000000000002, 9000000000L)]
        public void RoundTrip_String_Is_Lossless(double mantissa, long exponent)
        {
            var v = BigDouble.FromMantissaExponent(mantissa, exponent);
            var parsed = BigDouble.Parse(v.ToRoundTripString());
            Assert.That(parsed.Mantissa, Is.EqualTo(v.Mantissa));
            Assert.That(parsed.Exponent, Is.EqualTo(v.Exponent));
        }

        [Test]
        public void Geometric_Cost_Matches_Loop_And_MaxAffordable_Is_Consistent()
        {
            BigDouble baseCost = 5; double r = 1.13; long owned = 7;
            BigDouble loop = BigDouble.Zero;
            for (int i = 0; i < 10; i++) loop += baseCost * BigDouble.Pow(r, owned + i);
            Assert.That(BigDouble.GeometricSeriesCost(baseCost, r, owned, 10).ApproximatelyEquals(loop, 1e-9), Is.True);

            BigDouble budget = 1000;
            long n = BigDouble.MaxAffordable(baseCost, r, owned, budget);
            Assert.That(BigDouble.GeometricSeriesCost(baseCost, r, owned, n) <= budget, Is.True);
            Assert.That(BigDouble.GeometricSeriesCost(baseCost, r, owned, n + 1) > budget, Is.True);
        }
    }

    public class BigDoubleFormatterTests
    {
        [TestCase(0d, "0")]
        [TestCase(5.25d, "5.25")]
        [TestCase(42d, "42")]
        [TestCase(999d, "999")]
        [TestCase(1200d, "1.20K")]
        [TestCase(999999d, "999.99K")]
        [TestCase(3.45e6, "3.45M")]
        [TestCase(1.2e9, "1.20B")]
        [TestCase(1.5e12, "1.50T")]
        [TestCase(1e15, "1.00aa")]
        [TestCase(1.25e18, "1.25ab")]
        [TestCase(1e90, "1.00az")]
        [TestCase(1e93, "1.00ba")]
        public void Idle_Notation(double value, string expected)
        {
            BigDoubleFormatter.Notation = NumberNotation.Idle;
            Assert.That(BigDoubleFormatter.Format(new BigDouble(value)), Is.EqualTo(expected));
        }

        [Test]
        public void Falls_Back_To_Scientific_After_zz()
        {
            BigDoubleFormatter.Notation = NumberNotation.Idle;
            var v = BigDouble.FromMantissaExponent(2.5, 5000);
            Assert.That(BigDoubleFormatter.Format(v), Is.EqualTo("2.50e5000"));
        }

        [Test]
        public void Negative_And_Durations()
        {
            BigDoubleFormatter.Notation = NumberNotation.Idle;
            Assert.That(BigDoubleFormatter.Format(new BigDouble(-1500)), Is.EqualTo("-1.50K"));
            Assert.That(BigDoubleFormatter.Duration(45), Is.EqualTo("45s"));
            Assert.That(BigDoubleFormatter.Duration(725), Is.EqualTo("12m 05s"));
            Assert.That(BigDoubleFormatter.Duration(3 * 3600 + 20 * 60), Is.EqualTo("3h 20m"));
        }
    }
}
