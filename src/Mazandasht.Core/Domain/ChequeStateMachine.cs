using System;

namespace Mazandasht.Core.Domain
{
    /// <summary>Pure cheque lifecycle transition policy shared by UI services and automated tests.</summary>
    public static class ChequeStateMachine
    {
        public static bool IsAllowedTransition(string current, string target)
        {
            if (string.IsNullOrWhiteSpace(current) || string.IsNullOrWhiteSpace(target)) return false;
            current = current.Trim().ToUpperInvariant();
            target = target.Trim().ToUpperInvariant();
            if (current == "DRAFT") return target == "ISSUED" || target == "RECEIVED";
            if (current == "ISSUED") return target == "CLEARED" || target == "BOUNCED";
            if (current == "RECEIVED") return target == "DEPOSITED" || target == "ENDORSED" || target == "CLEARED" || target == "BOUNCED";
            if (current == "ENDORSED") return target == "DEPOSITED" || target == "BOUNCED";
            if (current == "DEPOSITED") return target == "CLEARED" || target == "BOUNCED";
            return false;
        }
    }
}