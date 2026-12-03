namespace Mazandasht.Core.Domain
{
    /// <summary>Operational direction of a weigh ticket. Historical tickets remain Unclassified until reviewed.</summary>
    public enum WeighTicketDirection
    {
        /// <summary>Legacy or not-yet-classified weigh ticket; cannot be invoiced.</summary>
        Unclassified = 0,
        /// <summary>Inbound goods; eligible as a source for a purchase invoice after manager approval.</summary>
        Inbound = 1,
        /// <summary>Outbound goods; eligible as the single source for a seller sales invoice after manager approval.</summary>
        Outbound = 2
    }
}