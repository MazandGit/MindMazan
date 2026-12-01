using System;
using System.Collections.Generic;
using System.Linq;

namespace Mazandasht.Core.Domain
{
    /// <summary>Deterministic proportional allocation with exact whole-unit reconciliation.</summary>
    public static class ProportionalAllocation
    {
        public static long[] Distribute(long total, IList<decimal> bases)
        {
            if (bases == null) throw new ArgumentNullException(nameof(bases));
            if (bases.Count == 0)
            {
                if (total != 0) throw new ArgumentException("برای تخصیص مبلغ، حداقل یک مبنا لازم است.", nameof(bases));
                return new long[0];
            }
            if (bases.Any(x => x < 0m))
                throw new ArgumentException("مبنای تخصیص نمی‌تواند منفی باشد.", nameof(bases));

            var result = new long[bases.Count];
            if (total == 0) return result;

            decimal basisTotal = bases.Sum();
            if (basisTotal <= 0m)
                throw new InvalidOperationException("مبلغ غیرصفر بدون مبنای مثبت قابل تخصیص نیست.");

            if (total == long.MinValue)
                throw new ArgumentOutOfRangeException(nameof(total), "مبلغ خارج از محدوده تخصیص است.");
            long magnitude = Math.Abs(total);
            long remaining = magnitude;

            for (int i = 0; i < bases.Count; i++)
            {
                long part;
                if (i == bases.Count - 1)
                {
                    part = remaining;
                }
                else
                {
                    decimal rounded = decimal.Round((decimal)magnitude * bases[i] / basisTotal, 0, MidpointRounding.AwayFromZero);
                    part = (long)rounded;
                    part = Math.Max(0L, Math.Min(remaining, part));
                }
                result[i] = total < 0 ? -part : part;
                remaining -= part;
            }

            return result;
        }
    }
}