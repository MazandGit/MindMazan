using System;
using System.Collections.Generic;
using System.Linq;

namespace Mazandasht.Core.Domain
{
    public sealed class JournalLine
    {
        public string AccountCode { get; set; }
        public long DebitRial { get; set; }
        public long CreditRial { get; set; }
    }

    public static class JournalEntryValidator
    {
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
            catch (OverflowException) { return false; }

            return debit > 0 && debit == credit;
        }
    }
}
