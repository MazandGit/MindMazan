using System.Collections.Generic;
using System.Linq;

namespace Mazandasht.Core.Domain
{
    /// <summary>One debit or credit line in a double-entry journal.</summary>
    public sealed class JournalLine
    {
        /// <summary>Stable account code.</summary>
        public string AccountCode { get; set; }
        /// <summary>Debit amount stored in whole Rial.</summary>
        public long DebitRial { get; set; }
        /// <summary>Credit amount stored in whole Rial.</summary>
        public long CreditRial { get; set; }
    }

    /// <summary>Validates fundamental double-entry journal invariants.</summary>
    public static class JournalEntryValidator
    {
        /// <summary>Returns true only when at least two valid lines balance exactly in Rial.</summary>
        public static bool IsBalanced(IEnumerable<JournalLine> lines)
        {
            if (lines == null) return false;
            var rows = lines.ToList();
            if (rows.Count < 2) return false;
            if (rows.Any(x => x == null || string.IsNullOrWhiteSpace(x.AccountCode) ||
                              x.DebitRial < 0 || x.CreditRial < 0 ||
                              (x.DebitRial > 0 && x.CreditRial > 0)))
                return false;

            long debit;
            long credit;
            try
            {
                debit = checked(rows.Sum(x => x.DebitRial));
                credit = checked(rows.Sum(x => x.CreditRial));
            }
            catch (System.OverflowException) { return false; }

            return debit > 0 && debit == credit;
        }
    }
}
