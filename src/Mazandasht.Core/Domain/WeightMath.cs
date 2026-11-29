using System;

namespace Mazandasht.Core.Domain
{
    /// <summary>Weight calculations with precision independent from currency.</summary>
    public static class WeightMath
    {
        /// <summary>Computes net weight and rejects negative or impossible gross/tare values.</summary>
        public static decimal Net(decimal grossKg, decimal tareKg)
        {
            if (grossKg < 0m) throw new ArgumentOutOfRangeException(nameof(grossKg));
            if (tareKg < 0m) throw new ArgumentOutOfRangeException(nameof(tareKg));
            if (tareKg > grossKg) throw new ArgumentException("Tare cannot exceed gross weight.");
            return grossKg - tareKg;
        }

        /// <summary>Applies an explicit precision policy; when round is false, the original decimal is preserved.</summary>
        public static decimal ApplyPrecision(decimal value, int decimalPlaces, bool round)
        {
            if (decimalPlaces < 0 || decimalPlaces > 6)
                throw new ArgumentOutOfRangeException(nameof(decimalPlaces));
            return round ? decimal.Round(value, decimalPlaces, MidpointRounding.AwayFromZero) : value;
        }
    }
}
