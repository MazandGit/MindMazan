using System;

namespace Mazandasht.Core.Domain
{
    /// <summary>All persisted monetary values are integer Rial. Toman is presentation-only.</summary>
    public static class MoneyMath
    {
        public static long RoundFinalRial(decimal amount)
        {
            return decimal.ToInt64(decimal.Round(amount, 0, MidpointRounding.AwayFromZero));
        }

        public static decimal RialToToman(long rial)
        {
            return rial / 10m;
        }

        public static long TomanToRial(decimal toman)
        {
            return RoundFinalRial(toman * 10m);
        }

        public static string FormatRial(long rial)
        {
            return rial.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
