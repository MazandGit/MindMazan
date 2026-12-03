using System;

namespace Mazandasht.Core.Domain
{
    public enum WeightRoundingMode
    {
        None = 0,
        DecimalPlaces = 1,
        Step = 2
    }

    public enum WeightRoundingDirection
    {
        Nearest = 0,
        Up = 1,
        Down = 2
    }

    /// <summary>Immutable-in-use policy snapshot persisted with each weigh ticket.</summary>
    public sealed class WeightRoundingPolicy
    {
        public WeightRoundingMode Mode { get; set; }
        public WeightRoundingDirection Direction { get; set; }
        public int DecimalPlaces { get; set; }
        public decimal StepKg { get; set; }

        public static WeightRoundingPolicy NoRounding()
        {
            return new WeightRoundingPolicy
            {
                Mode = WeightRoundingMode.None,
                Direction = WeightRoundingDirection.Nearest,
                DecimalPlaces = 3,
                StepKg = 1m
            };
        }
    }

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

        /// <summary>Applies a configured weight rounding policy; money rounding must use MoneyMath instead.</summary>
        public static decimal ApplyRounding(decimal value, WeightRoundingPolicy policy)
        {
            if (value < 0m) throw new ArgumentOutOfRangeException(nameof(value));
            if (policy == null) policy = WeightRoundingPolicy.NoRounding();

            switch (policy.Mode)
            {
                case WeightRoundingMode.None:
                    return value;
                case WeightRoundingMode.DecimalPlaces:
                    if (policy.DecimalPlaces < 0 || policy.DecimalPlaces > 6)
                        throw new ArgumentOutOfRangeException(nameof(policy.DecimalPlaces));
                    return Round(value, policy.DecimalPlaces, policy.Direction);
                case WeightRoundingMode.Step:
                    if (policy.StepKg <= 0m)
                        throw new ArgumentOutOfRangeException(nameof(policy.StepKg));
                    decimal units = value / policy.StepKg;
                    decimal roundedUnits;
                    switch (policy.Direction)
                    {
                        case WeightRoundingDirection.Up:
                            roundedUnits = decimal.Ceiling(units);
                            break;
                        case WeightRoundingDirection.Down:
                            roundedUnits = decimal.Floor(units);
                            break;
                        case WeightRoundingDirection.Nearest:
                            roundedUnits = decimal.Round(units, 0, MidpointRounding.AwayFromZero);
                            break;
                        default:
                            throw new ArgumentOutOfRangeException(nameof(policy.Direction));
                    }
                    return roundedUnits * policy.StepKg;
                default:
                    throw new ArgumentOutOfRangeException(nameof(policy.Mode));
            }
        }

        private static decimal Round(decimal value, int decimalPlaces, WeightRoundingDirection direction)
        {
            switch (direction)
            {
                case WeightRoundingDirection.Up:
                    decimal upFactor = (decimal)Math.Pow(10, decimalPlaces);
                    return decimal.Ceiling(value * upFactor) / upFactor;
                case WeightRoundingDirection.Down:
                    decimal downFactor = (decimal)Math.Pow(10, decimalPlaces);
                    return decimal.Floor(value * downFactor) / downFactor;
                case WeightRoundingDirection.Nearest:
                    return decimal.Round(value, decimalPlaces, MidpointRounding.AwayFromZero);
                default:
                    throw new ArgumentOutOfRangeException(nameof(direction));
            }
        }
    }
}
