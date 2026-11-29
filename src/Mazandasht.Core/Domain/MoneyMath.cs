using System;

namespace Mazandasht.Core.Domain
{
    /// <summary>Exact money conversions. The persisted base unit is Rial.</summary>
    public static class MoneyMath
    {
        /// <summary>Rounds the final calculated amount to the nearest whole Rial, midpoint away from zero.</summary>
        public static long RoundFinalRial(decimal amount)
        {
            return decimal.ToInt64(decimal.Round(amount, 0, MidpointRounding.AwayFromZero));
        }

        /// <summary>Converts an integer Rial amount to display-only Toman.</summary>
        public static decimal RialToToman(long rial)
        {
            return rial / 10m;
        }

        /// <summary>Converts a Toman input to whole Rial using the final Rial rounding policy.</summary>
        public static long TomanToRial(decimal toman)
        {
            return RoundFinalRial(toman * 10m);
        }

        /// <summary>Formats Rial without changing its stored value.</summary>
        public static string FormatRial(long rial)
        {
            return rial.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
