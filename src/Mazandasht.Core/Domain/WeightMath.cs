using System;

namespace Mazandasht.Core.Domain
{
    /// <summary>Weight precision is independent of monetary precision.</summary>
    public static class WeightMath
    {
        public static decimal Net(decimal grossKg, decimal tareKg)
        {
            if (grossKg < 0m) throw new ArgumentOutOfRangeException(nameof(grossKg));
            if (tareKg < 0m) throw new ArgumentOutOfRangeException(nameof(tareKg));
            if (tareKg > grossKg) throw new ArgumentException("Tare cannot exceed gross weight.");
            return grossKg - tareKg;
        }

        public static decimal ApplyPrecision(decimal value, int decimalPlaces, bool round)
        {
            if (decimalPlaces < 0 || decimalPlaces > 6)
                throw new ArgumentOutOfRangeException(nameof(decimalPlaces));
            return round ? decimal.Round(value, decimalPlaces, MidpointRounding.AwayFromZero) : value;
        }
    }
}
